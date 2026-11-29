using System.Text.Json.Serialization;
using System.Threading.RateLimiting;
using HomeToSchool.Api;
using HomeToSchool.Core.Compliance;
using HomeToSchool.Core.Domain;
using HomeToSchool.Core.Planning;
using HomeToSchool.Core.Storage;
using HomeToSchool.Core.Synthetic;
using HomeToSchool.Core.Travel;
using HomeToSchool.Optimisation;
using HomeToSchool.Persistence;
using Microsoft.AspNetCore.RateLimiting;

var builder = WebApplication.CreateBuilder(args);

builder.Services.ConfigureHttpJsonOptions(json => json.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));
builder.Services.AddProblemDetails();
builder.Services.AddHealthChecks();

// Each planning run keeps a CPU core busy for several seconds, so only a few may run at once.
builder.Services.AddRateLimiter(limiter =>
{
    limiter.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    limiter.AddConcurrencyLimiter(RateLimits.Planning, options =>
    {
        options.PermitLimit = builder.Configuration.GetValue("Planning:MaxConcurrentRuns", 2);
        options.QueueLimit = 4;
        options.QueueProcessingOrder = QueueProcessingOrder.OldestFirst;
    });
});

// Travel times come from OSRM when a server is configured, otherwise from a straight-line estimate.
var straightLine = new StraightLineRoadNetwork();
var osrmBaseUrl = builder.Configuration["Osrm:BaseUrl"];
if (string.IsNullOrWhiteSpace(osrmBaseUrl))
{
    builder.Services.AddSingleton<IRoadNetwork>(straightLine);
}
else
{
    builder.Services.AddHttpClient<OsrmRoadNetwork>(client =>
    {
        client.BaseAddress = new Uri(osrmBaseUrl.TrimEnd('/') + "/");
        client.Timeout = TimeSpan.FromSeconds(20);
    });
    builder.Services.AddTransient<IRoadNetwork>(services =>
        new FallbackRoadNetwork(services.GetRequiredService<OsrmRoadNetwork>(), straightLine));
}

builder.Services.AddSingleton<IRoutingSolver, OrToolsRoutingSolver>();
builder.Services.AddTransient<RoutePlanner>();

// Saved runs go to PostgreSQL when a database is configured, otherwise they are kept in memory.
var databaseConnection = builder.Configuration.GetConnectionString("Database");
var usePostgres = !string.IsNullOrWhiteSpace(databaseConnection);
if (usePostgres)
{
    builder.Services.AddPostgresPlanStore(databaseConnection!);
}
else
{
    builder.Services.AddSingleton<IPlanStore, InMemoryPlanStore>();
}

var app = builder.Build();

if (usePostgres)
{
    await app.Services.InitialisePostgresPlanStoreAsync();
}

app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseRateLimiter();

// Serves the built web app from wwwroot when it is there (see web/README.md).
app.UseDefaultFiles();
app.UseStaticFiles();

app.MapHealthChecks("/healthz");

var api = app.MapGroup("/api");

api.MapGet("/info", (IRoadNetwork roadNetwork, IPlanStore store) => new ApiInfo(
    "Home to School route planner",
    roadNetwork.Name,
    ScenarioValidator.MaxPupils,
    store.Name));

api.MapGet("/scenarios/sample", (int? pupils, int? seed, DateOnly? weekOf) =>
{
    var count = pupils ?? 60;
    if (count is < 1 or > ScenarioValidator.MaxPupils)
    {
        return Results.ValidationProblem(new Dictionary<string, string[]>
        {
            ["pupils"] = [$"Must be between 1 and {ScenarioValidator.MaxPupils}."],
        });
    }

    // With a week, a few pupils are away on odd days and the fleet has compliance records, a few of them lapsed.
    return Results.Ok(SyntheticScenarioGenerator.Generate(count, seed ?? 42, weekOf));
});

api.MapGet("/compliance/sample", (int? vehicles, int? seed, DateOnly? asOf, int? warnWithinDays) =>
{
    var count = vehicles ?? 12;
    if (count is < 1 or > 100)
    {
        return Results.ValidationProblem(new Dictionary<string, string[]> { ["vehicles"] = ["Must be between 1 and 100."] });
    }

    var window = warnWithinDays ?? ComplianceEvaluator.DefaultWarnWithinDays;
    if (window is < 1 or > 365)
    {
        return Results.ValidationProblem(new Dictionary<string, string[]> { ["warnWithinDays"] = ["Must be between 1 and 365."] });
    }

    var date = asOf ?? DateOnly.FromDateTime(DateTime.UtcNow);
    var fleet = SyntheticComplianceGenerator.Fleet(count, seed ?? 42);
    return Results.Ok(ComplianceEvaluator.ForFleet(fleet, date, window));
});

api.MapPost("/plans", async (PlanRequest request, RoutePlanner planner, ILogger<Program> logger, CancellationToken cancellationToken) =>
{
    var options = request.Options ?? new PlanningOptions();
    var errors = ScenarioValidator.Validate(request.Scenario).Concat(options.Validate()).ToArray();
    if (errors.Length > 0)
    {
        return Results.ValidationProblem(new Dictionary<string, string[]> { ["request"] = errors });
    }

    var result = await planner.PlanAsync(request.Scenario!, options, cancellationToken);

    logger.LogInformation(
        "Planned {Assigned}/{Pupils} pupils on {Vehicles} vehicles in {Elapsed} ms ({Status}, travel times: {Source})",
        result.Summary.PupilsAssigned, result.Summary.Pupils, result.Summary.VehiclesUsed,
        result.ElapsedMilliseconds, result.SolverStatus, result.TravelSource);

    if (result.ValidationIssues.Count > 0)
    {
        // The independent check disagrees with the optimiser: a bug, and worth shouting about.
        logger.LogError("Plan failed validation: {Issues}", string.Join(" | ", result.ValidationIssues));
    }

    return Results.Ok(result);
}).RequireRateLimiting(RateLimits.Planning);

// Saved runs: plan and keep the result, then list, fetch or remove it later.
api.MapPost("/runs", async (SaveRunRequest request, RoutePlanner planner, IPlanStore store, ILogger<Program> logger, CancellationToken cancellationToken) =>
{
    var options = request.Options ?? new PlanningOptions();
    var errors = ScenarioValidator.Validate(request.Scenario).Concat(options.Validate()).ToArray();
    if (errors.Length > 0)
    {
        return Results.ValidationProblem(new Dictionary<string, string[]> { ["request"] = errors });
    }

    var result = await planner.PlanAsync(request.Scenario!, options, cancellationToken);
    var saved = await store.SaveAsync(request.Name ?? "", request.Scenario!, options, result, cancellationToken);

    logger.LogInformation("Saved run {Id} \"{Name}\" to the {Store} store", saved.Id, saved.Name, store.Name);

    // The whole run goes back, so the caller can show exactly what was saved without asking again.
    return Results.Created($"/api/runs/{saved.Id}", saved);
}).RequireRateLimiting(RateLimits.Planning);

api.MapGet("/runs", async (int? limit, IPlanStore store, CancellationToken cancellationToken) =>
    Results.Ok(await store.ListAsync(limit ?? 50, cancellationToken)));

api.MapGet("/runs/{id:guid}", async (Guid id, IPlanStore store, CancellationToken cancellationToken) =>
    await store.GetAsync(id, cancellationToken) is { } run ? Results.Ok(run) : Results.NotFound());

api.MapDelete("/runs/{id:guid}", async (Guid id, IPlanStore store, CancellationToken cancellationToken) =>
    await store.DeleteAsync(id, cancellationToken) ? Results.NoContent() : Results.NotFound());

// Progress: drivers mark stops as done on their run sheets, and the office reads how far every route has got.
api.MapGet("/runs/{id:guid}/progress", async (Guid id, IPlanStore store, CancellationToken cancellationToken) =>
{
    var run = await store.GetAsync(id, cancellationToken);
    return run is null
        ? Results.NotFound()
        : Results.Ok(RunProgress.For(run, await store.GetTicksAsync(id, cancellationToken)));
});

api.MapPut("/runs/{id:guid}/routes/{route:int}/stops/{stop:int}", async (Guid id, int route, int stop, StopDoneRequest request, IPlanStore store, CancellationToken cancellationToken) =>
{
    var run = await store.GetAsync(id, cancellationToken);
    if (run is null || !RunProgress.HasStop(run, route, stop))
    {
        return Results.NotFound();
    }

    await store.SetTickAsync(id, route, stop, request.Done, cancellationToken);
    return Results.NoContent();
});

// An unknown API path is a 404, not the web app's page.
api.MapFallback(() => Results.NotFound());

if (!File.Exists(Path.Combine(app.Environment.WebRootPath ?? "wwwroot", "index.html")))
{
    app.MapGet("/", () => Results.Text(
        "The API is running, but the web app has not been built yet. See web/README.md, or try /api/scenarios/sample?pupils=10"));
}
else
{
    app.MapFallbackToFile("index.html");
}

app.Run();

using System.Text.Json.Serialization;
using System.Threading.RateLimiting;
using HomeToSchool.Api;
using HomeToSchool.Core.Compliance;
using HomeToSchool.Core.Domain;
using HomeToSchool.Core.Planning;
using HomeToSchool.Core.Synthetic;
using HomeToSchool.Core.Travel;
using HomeToSchool.Optimisation;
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

var app = builder.Build();

app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseRateLimiter();

// Serves the built web app from wwwroot when it is there (see web/README.md).
app.UseDefaultFiles();
app.UseStaticFiles();

app.MapHealthChecks("/healthz");

var api = app.MapGroup("/api");

api.MapGet("/info", (IRoadNetwork roadNetwork) => new ApiInfo(
    "Home to School route planner",
    roadNetwork.Name,
    ScenarioValidator.MaxPupils));

api.MapGet("/scenarios/sample", (int? pupils, int? seed) =>
{
    var count = pupils ?? 60;
    if (count is < 1 or > ScenarioValidator.MaxPupils)
    {
        return Results.ValidationProblem(new Dictionary<string, string[]>
        {
            ["pupils"] = [$"Must be between 1 and {ScenarioValidator.MaxPupils}."],
        });
    }

    return Results.Ok(SyntheticScenarioGenerator.Generate(count, seed ?? 42));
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

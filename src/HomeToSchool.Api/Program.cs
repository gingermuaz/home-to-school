using System.Security.Claims;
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
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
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

    // Guessing a password gets ten tries a minute from one address.
    limiter.AddPolicy(RateLimits.SignIn, http => RateLimitPartition.GetFixedWindowLimiter(
        http.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 10, Window = TimeSpan.FromMinutes(1) }));
});

// The office signs in and is remembered by a cookie. This is an API, so a request that
// is not signed in gets a 401 to act on, not a redirect to a page.
builder.Services.Configure<AuthOptions>(builder.Configuration.GetSection("Auth"));
builder.Services.AddSingleton<OfficeAccount>();
builder.Services
    .AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.Cookie.Name = "home-to-school";
        options.Cookie.HttpOnly = true;
        options.Cookie.SameSite = SameSiteMode.Strict;
        options.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
        options.ExpireTimeSpan = TimeSpan.FromHours(12);
        options.SlidingExpiration = true;
        options.Events.OnRedirectToLogin = context =>
        {
            context.Response.StatusCode = StatusCodes.Status401Unauthorized;
            return Task.CompletedTask;
        };
        options.Events.OnRedirectToAccessDenied = context =>
        {
            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            return Task.CompletedTask;
        };
    });
builder.Services.AddAuthorization();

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

// Made now, not on the first sign-in, so a password that is too short stops the app from starting.
var office = app.Services.GetRequiredService<OfficeAccount>();
if (office.GeneratedPassword is { } madeUp)
{
    app.Logger.LogWarning(
        "No office password is set, so one has been made up for this run. Sign in as {Username} with the password {Password}. Set Auth__OfficePassword to choose your own.",
        office.Username,
        madeUp);
}

app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();

// Serves the built web app from wwwroot when it is there (see web/README.md).
app.UseDefaultFiles();
app.UseStaticFiles();

app.MapHealthChecks("/healthz");

// Everything under /api needs the office to be signed in, unless it says otherwise.
var api = app.MapGroup("/api").RequireAuthorization();

api.MapGet("/info", (IRoadNetwork roadNetwork, IPlanStore store) => new ApiInfo(
    "Home to School route planner",
    roadNetwork.Name,
    ScenarioValidator.MaxPupils,
    store.Name)).AllowAnonymous();

// Signing in, finding out who is signed in, and signing out.
api.MapPost("/session", async (SignInRequest request, OfficeAccount account, HttpContext http) =>
{
    if (!account.Accepts(request.Username, request.Password))
    {
        return Results.Problem(statusCode: StatusCodes.Status401Unauthorized, title: "That username or password is not right.");
    }

    var identity = new ClaimsIdentity(
        [new Claim(ClaimTypes.Name, account.Username), new Claim(ClaimTypes.Role, Roles.Office)],
        CookieAuthenticationDefaults.AuthenticationScheme);
    await http.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, new ClaimsPrincipal(identity));

    return Results.Ok(new SessionInfo(account.Username));
}).AllowAnonymous().RequireRateLimiting(RateLimits.SignIn);

// Asking who is signed in is not an error when nobody is, so this answers either way.
api.MapGet("/session", (ClaimsPrincipal user) =>
    new SessionInfo(user.Identity is { IsAuthenticated: true } identity ? identity.Name : null)).AllowAnonymous();

api.MapDelete("/session", async (HttpContext http) =>
{
    await http.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
    return Results.NoContent();
}).AllowAnonymous();

api.MapGet("/areas", () => new AreaList(RealSchools.Areas, RealSchools.Source));

api.MapGet("/scenarios/sample", (int? pupils, int? seed, DateOnly? weekOf, string? area) =>
{
    var count = pupils ?? 60;
    if (count is < 1 or > ScenarioValidator.MaxPupils)
    {
        return Results.ValidationProblem(new Dictionary<string, string[]>
        {
            ["pupils"] = [$"Must be between 1 and {ScenarioValidator.MaxPupils}."],
        });
    }

    // With an area, the schools are real ones there; everything else is still made up.
    if (string.IsNullOrEmpty(area)) area = null;
    if (area is not null && !RealSchools.Areas.Contains(area, StringComparer.Ordinal))
    {
        return Results.ValidationProblem(new Dictionary<string, string[]>
        {
            ["area"] = [$"Must be one of: {string.Join(", ", RealSchools.Areas)}."],
        });
    }

    // With a week, a few pupils are away on odd days and the fleet has compliance records, a few of them lapsed.
    return Results.Ok(SyntheticScenarioGenerator.Generate(count, seed ?? 42, weekOf, area));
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

// A link to one route's run sheet, for the office to send to its driver.
api.MapPost("/runs/{id:guid}/routes/{route:int}/sheet-link", async (Guid id, int route, IPlanStore store, CancellationToken cancellationToken) =>
{
    var run = await store.GetAsync(id, cancellationToken);
    if (run is null || !RunProgress.HasStop(run, route, 0))
    {
        return Results.NotFound();
    }

    var (token, link) = await SheetAccess.CreateAsync(store, id, route, DateTime.UtcNow, cancellationToken);
    return Results.Ok(new SheetLinkResponse(token, link.ExpiresAtUtc));
});

// A driver has no account. The token in their link is what lets them in, to their own route and nothing else.
api.MapGet("/sheets/{token}", async (string token, IPlanStore store, CancellationToken cancellationToken) =>
{
    if (await SheetAccess.OpenAsync(store, token, DateTime.UtcNow, cancellationToken) is not var (run, link))
    {
        return Results.NotFound();
    }

    var ticks = await store.GetTicksAsync(run.Id, cancellationToken);
    return Results.Ok(DriverSheet.For(run, link.RouteNumber, ticks));
}).AllowAnonymous();

api.MapPut("/sheets/{token}/stops/{stop:int}", async (string token, int stop, StopDoneRequest request, IPlanStore store, CancellationToken cancellationToken) =>
{
    if (await SheetAccess.OpenAsync(store, token, DateTime.UtcNow, cancellationToken) is not var (run, link)
        || !RunProgress.HasStop(run, link.RouteNumber, stop))
    {
        return Results.NotFound();
    }

    await store.SetTickAsync(run.Id, link.RouteNumber, stop, request.Done, cancellationToken);
    return Results.NoContent();
}).AllowAnonymous();

// An unknown API path is a 404, not the web app's page.
api.MapFallback(() => Results.NotFound()).AllowAnonymous();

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

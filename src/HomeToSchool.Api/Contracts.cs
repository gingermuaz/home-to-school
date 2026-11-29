using HomeToSchool.Core.Domain;
using HomeToSchool.Core.Planning;

namespace HomeToSchool.Api;

/// <summary>Body of POST /api/plans. Options may be omitted to use the defaults.</summary>
public sealed record PlanRequest(Scenario? Scenario, PlanningOptions? Options);

/// <summary>Body of POST /api/runs: plan the scenario, then keep the result under a name.</summary>
public sealed record SaveRunRequest(string? Name, Scenario? Scenario, PlanningOptions? Options);

/// <summary>Body of PUT /api/runs/{id}/routes/{route}/stops/{stop}: mark the stop as done, or as not done after all.</summary>
public sealed record StopDoneRequest(bool Done);

/// <summary>Body of POST /api/session: sign in.</summary>
public sealed record SignInRequest(string? Username, string? Password);

/// <summary>Who is signed in. The username is null when nobody is.</summary>
public sealed record SessionInfo(string? Username);

/// <summary>A new link to a route's run sheet. The token is given once, here, and cannot be asked for again.</summary>
public sealed record SheetLinkResponse(string Token, DateTime ExpiresAtUtc);

public sealed record ApiInfo(string Name, string TravelTimeSource, int MaxPupils, string RunStore);

/// <summary>The areas a sample scenario can be built around, with where their real schools come from.</summary>
public sealed record AreaList(IReadOnlyList<string> Areas, string Source);

internal static class RateLimits
{
    public const string Planning = "planning";

    public const string SignIn = "sign-in";
}

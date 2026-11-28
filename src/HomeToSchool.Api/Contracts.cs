using HomeToSchool.Core.Domain;
using HomeToSchool.Core.Planning;

namespace HomeToSchool.Api;

/// <summary>Body of POST /api/plans. Options may be omitted to use the defaults.</summary>
public sealed record PlanRequest(Scenario? Scenario, PlanningOptions? Options);

public sealed record ApiInfo(string Name, string TravelTimeSource, int MaxPupils);

internal static class RateLimits
{
    public const string Planning = "planning";
}

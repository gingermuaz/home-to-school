using HomeToSchool.Core.Domain;
using HomeToSchool.Core.Planning;

namespace HomeToSchool.Core.Storage;

/// <summary>A planning run kept for later: what was asked for and what came back.</summary>
public sealed record SavedRun(
    Guid Id,
    DateTime CreatedAtUtc,
    string Name,
    Scenario Scenario,
    PlanningOptions Options,
    PlanResult Result);

/// <summary>The lightweight view of a saved run, for lists. Holds headline figures only.</summary>
/// <param name="DailySaving">Against the single-occupancy baseline, which is a deliberate worst case.</param>
/// <param name="TravelSource">Where travel times came from, so a saving built on estimates is never mistaken for one built on road data.</param>
public sealed record SavedRunSummary(
    Guid Id,
    DateTime CreatedAtUtc,
    string Name,
    int Pupils,
    int PupilsAssigned,
    int VehiclesUsed,
    decimal DailyCost,
    decimal DailySaving,
    string TravelSource)
{
    public static SavedRunSummary From(SavedRun run) => new(
        run.Id,
        run.CreatedAtUtc,
        run.Name,
        run.Result.Summary.Pupils,
        run.Result.Summary.PupilsAssigned,
        run.Result.Summary.VehiclesUsed,
        run.Result.Summary.DailyCost,
        run.Result.Summary.DailySaving,
        run.Result.TravelSource);
}

/// <summary>
/// Stores planning runs. There are two implementations: in memory (the default,
/// needing nothing) and PostgreSQL (when a database is configured).
/// </summary>
public interface IPlanStore
{
    /// <summary>A short name for where runs are kept, so the API can say which store is in use.</summary>
    string Name { get; }

    Task<SavedRun> SaveAsync(string name, Scenario scenario, PlanningOptions options, PlanResult result, CancellationToken cancellationToken = default);

    /// <summary>The most recent runs first.</summary>
    Task<IReadOnlyList<SavedRunSummary>> ListAsync(int limit = 50, CancellationToken cancellationToken = default);

    Task<SavedRun?> GetAsync(Guid id, CancellationToken cancellationToken = default);

    Task<bool> DeleteAsync(Guid id, CancellationToken cancellationToken = default);
}

/// <summary>Shared rules for a run's name, so every store treats it the same way.</summary>
public static class RunNames
{
    public const int MaxLength = 120;

    public static string Clean(string? name)
    {
        var trimmed = name?.Trim();
        if (string.IsNullOrEmpty(trimmed)) return "Untitled run";
        return trimmed.Length <= MaxLength ? trimmed : trimmed[..MaxLength];
    }
}

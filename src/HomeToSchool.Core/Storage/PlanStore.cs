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

    /// <summary>Deleting a run also removes the stops marked as done on it and the links to its run sheets.</summary>
    Task<bool> DeleteAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>The stops marked as done on a run's routes. Empty if there are none, or no such run.</summary>
    Task<IReadOnlyList<StopTick>> GetTicksAsync(Guid runId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Marks a stop as done, or as not done after all. Doing either twice changes nothing.
    /// The caller checks first that the run has that route and stop (see <see cref="RunProgress.HasStop"/>).
    /// </summary>
    Task SetTickAsync(Guid runId, int routeNumber, int stopIndex, bool done, CancellationToken cancellationToken = default);

    /// <summary>Records a link to a route's run sheet under the hash of its token (see <see cref="SheetAccess"/>).</summary>
    Task AddSheetLinkAsync(string tokenHash, SheetLink link, CancellationToken cancellationToken = default);

    /// <summary>The link recorded under that hash, expired or not, or null if there is none.</summary>
    Task<SheetLink?> FindSheetLinkAsync(string tokenHash, CancellationToken cancellationToken = default);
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

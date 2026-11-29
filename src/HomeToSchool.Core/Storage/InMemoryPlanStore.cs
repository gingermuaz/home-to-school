using System.Collections.Concurrent;
using HomeToSchool.Core.Domain;
using HomeToSchool.Core.Planning;

namespace HomeToSchool.Core.Storage;

/// <summary>
/// Keeps saved runs in memory for the life of the process. This is the default
/// store: it needs no database, so the app runs with no setup. Runs are lost when
/// the process stops.
/// </summary>
public sealed class InMemoryPlanStore : IPlanStore
{
    public const string StoreName = "in-memory";

    // A sequence number gives a stable newest-first order even when two runs are saved in the same instant.
    private readonly ConcurrentDictionary<Guid, (SavedRun Run, long Sequence)> _runs = new();
    private long _sequence;

    public string Name => StoreName;

    public Task<SavedRun> SaveAsync(string name, Scenario scenario, PlanningOptions options, PlanResult result, CancellationToken cancellationToken = default)
    {
        var run = new SavedRun(Guid.NewGuid(), DateTime.UtcNow, RunNames.Clean(name), scenario, options, result);
        _runs[run.Id] = (run, Interlocked.Increment(ref _sequence));
        return Task.FromResult(run);
    }

    public Task<IReadOnlyList<SavedRunSummary>> ListAsync(int limit = 50, CancellationToken cancellationToken = default)
    {
        IReadOnlyList<SavedRunSummary> summaries = _runs.Values
            .OrderByDescending(entry => entry.Sequence)
            .Take(Math.Clamp(limit, 1, 200))
            .Select(entry => SavedRunSummary.From(entry.Run))
            .ToList();

        return Task.FromResult(summaries);
    }

    public Task<SavedRun?> GetAsync(Guid id, CancellationToken cancellationToken = default) =>
        Task.FromResult(_runs.TryGetValue(id, out var entry) ? entry.Run : null);

    public Task<bool> DeleteAsync(Guid id, CancellationToken cancellationToken = default) =>
        Task.FromResult(_runs.TryRemove(id, out _));
}

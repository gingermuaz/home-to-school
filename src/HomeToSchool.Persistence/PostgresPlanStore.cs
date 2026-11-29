using HomeToSchool.Core.Domain;
using HomeToSchool.Core.Planning;
using HomeToSchool.Core.Storage;
using Microsoft.EntityFrameworkCore;

namespace HomeToSchool.Persistence;

/// <summary>Stores planning runs in PostgreSQL through Entity Framework.</summary>
public sealed class PostgresPlanStore(PlanDbContext db) : IPlanStore
{
    public const string StoreName = "PostgreSQL";

    public string Name => StoreName;

    public async Task<SavedRun> SaveAsync(string name, Scenario scenario, PlanningOptions options, PlanResult result, CancellationToken cancellationToken = default)
    {
        var run = new SavedRun(Guid.NewGuid(), DateTime.UtcNow, RunNames.Clean(name), scenario, options, result);

        db.Runs.Add(new StoredRun
        {
            Id = run.Id,
            CreatedAtUtc = run.CreatedAtUtc,
            Name = run.Name,
            Pupils = result.Summary.Pupils,
            PupilsAssigned = result.Summary.PupilsAssigned,
            VehiclesUsed = result.Summary.VehiclesUsed,
            DailyCost = result.Summary.DailyCost,
            DailySaving = result.Summary.DailySaving,
            TravelSource = result.TravelSource,
            ScenarioJson = RunJson.Serialize(scenario),
            OptionsJson = RunJson.Serialize(options),
            ResultJson = RunJson.Serialize(result),
        });

        await db.SaveChangesAsync(cancellationToken);
        return run;
    }

    public async Task<IReadOnlyList<SavedRunSummary>> ListAsync(int limit = 50, CancellationToken cancellationToken = default)
    {
        // Only the headline columns are read; the JSON stays in the database.
        return await db.Runs
            .AsNoTracking()
            .OrderByDescending(r => r.CreatedAtUtc)
            .Take(Math.Clamp(limit, 1, 200))
            .Select(r => new SavedRunSummary(r.Id, r.CreatedAtUtc, r.Name, r.Pupils, r.PupilsAssigned, r.VehiclesUsed, r.DailyCost, r.DailySaving, r.TravelSource))
            .ToListAsync(cancellationToken);
    }

    public async Task<SavedRun?> GetAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var row = await db.Runs.AsNoTracking().FirstOrDefaultAsync(r => r.Id == id, cancellationToken);
        if (row is null) return null;

        return new SavedRun(
            row.Id,
            row.CreatedAtUtc,
            row.Name,
            RunJson.Deserialize<Scenario>(row.ScenarioJson),
            RunJson.Deserialize<PlanningOptions>(row.OptionsJson),
            RunJson.Deserialize<PlanResult>(row.ResultJson));
    }

    // The database removes a run's stop marks and run sheet links with it (see their scripts).
    public async Task<bool> DeleteAsync(Guid id, CancellationToken cancellationToken = default) =>
        await db.Runs.Where(r => r.Id == id).ExecuteDeleteAsync(cancellationToken) > 0;

    public async Task<IReadOnlyList<StopTick>> GetTicksAsync(Guid runId, CancellationToken cancellationToken = default)
    {
        return await db.Ticks
            .AsNoTracking()
            .Where(t => t.RunId == runId)
            .OrderBy(t => t.RouteNumber)
            .ThenBy(t => t.StopIndex)
            .Select(t => new StopTick(t.RouteNumber, t.StopIndex, t.DoneAtUtc))
            .ToListAsync(cancellationToken);
    }

    public async Task SetTickAsync(Guid runId, int routeNumber, int stopIndex, bool done, CancellationToken cancellationToken = default)
    {
        if (!done)
        {
            await db.Ticks
                .Where(t => t.RunId == runId && t.RouteNumber == routeNumber && t.StopIndex == stopIndex)
                .ExecuteDeleteAsync(cancellationToken);
            return;
        }

        // One statement, so marking a stop twice, or from two phones at once, cannot fail and
        // never moves the time it was first marked. A run deleted a moment ago is simply not marked.
        var now = DateTime.UtcNow;
        await db.Database.ExecuteSqlAsync(
            $"""
            INSERT INTO stop_ticks ("RunId", "RouteNumber", "StopIndex", "DoneAtUtc")
            SELECT {runId}, {routeNumber}, {stopIndex}, {now}
            WHERE EXISTS (SELECT 1 FROM plan_runs WHERE "Id" = {runId})
            ON CONFLICT DO NOTHING
            """,
            cancellationToken);
    }

    public async Task AddSheetLinkAsync(string tokenHash, SheetLink link, CancellationToken cancellationToken = default)
    {
        db.SheetLinks.Add(new StoredSheetLink
        {
            TokenHash = tokenHash,
            RunId = link.RunId,
            RouteNumber = link.RouteNumber,
            ExpiresAtUtc = link.ExpiresAtUtc,
        });

        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<SheetLink?> FindSheetLinkAsync(string tokenHash, CancellationToken cancellationToken = default)
    {
        var row = await db.SheetLinks.AsNoTracking().FirstOrDefaultAsync(l => l.TokenHash == tokenHash, cancellationToken);
        return row is null ? null : new SheetLink(row.RunId, row.RouteNumber, row.ExpiresAtUtc);
    }
}

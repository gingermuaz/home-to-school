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

    public async Task<bool> DeleteAsync(Guid id, CancellationToken cancellationToken = default) =>
        await db.Runs.Where(r => r.Id == id).ExecuteDeleteAsync(cancellationToken) > 0;
}

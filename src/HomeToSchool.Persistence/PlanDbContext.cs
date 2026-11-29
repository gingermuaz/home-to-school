using HomeToSchool.Core.Storage;
using Microsoft.EntityFrameworkCore;

namespace HomeToSchool.Persistence;

/// <summary>
/// How the tables are read and written. The tables themselves are made by the
/// scripts in the Migrations folder, so the two must be kept in step by hand:
/// a change here needs a new script, and the names here must match the scripts'.
/// </summary>
public sealed class PlanDbContext(DbContextOptions<PlanDbContext> options) : DbContext(options)
{
    public DbSet<StoredRun> Runs => Set<StoredRun>();

    public DbSet<StoredStopTick> Ticks => Set<StoredStopTick>();

    public DbSet<StoredSheetLink> SheetLinks => Set<StoredSheetLink>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        var run = modelBuilder.Entity<StoredRun>();

        run.ToTable("plan_runs");
        run.HasKey(r => r.Id);
        run.Property(r => r.Name).HasMaxLength(RunNames.MaxLength);
        run.Property(r => r.TravelSource).HasMaxLength(100);
        run.Property(r => r.DailyCost).HasPrecision(12, 2);
        run.Property(r => r.DailySaving).HasPrecision(12, 2);

        // Lists are always "most recent first".
        run.HasIndex(r => r.CreatedAtUtc);

        var tick = modelBuilder.Entity<StoredStopTick>();

        tick.ToTable("stop_ticks");
        tick.HasKey(t => new { t.RunId, t.RouteNumber, t.StopIndex });

        var link = modelBuilder.Entity<StoredSheetLink>();

        link.ToTable("sheet_links");
        link.HasKey(l => l.TokenHash);
        link.Property(l => l.TokenHash).HasMaxLength(64);
    }
}

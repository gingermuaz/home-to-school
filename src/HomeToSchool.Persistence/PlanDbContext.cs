using HomeToSchool.Core.Storage;
using Microsoft.EntityFrameworkCore;

namespace HomeToSchool.Persistence;

public sealed class PlanDbContext(DbContextOptions<PlanDbContext> options) : DbContext(options)
{
    public DbSet<StoredRun> Runs => Set<StoredRun>();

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
    }
}

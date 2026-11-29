using HomeToSchool.Core.Storage;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace HomeToSchool.Persistence;

public static class PersistenceServiceCollectionExtensions
{
    /// <summary>Stores planning runs in PostgreSQL. Without this, the API keeps them in memory.</summary>
    public static IServiceCollection AddPostgresPlanStore(this IServiceCollection services, string connectionString)
    {
        services.AddDbContext<PlanDbContext>(options => options.UseNpgsql(connectionString));
        services.AddScoped<IPlanStore, PostgresPlanStore>();
        return services;
    }

    /// <summary>
    /// Creates the tables if they are not there yet. Call once at startup. The database
    /// may still be starting when the app does, so this retries for a short while.
    /// </summary>
    public static async Task InitialisePostgresPlanStoreAsync(this IServiceProvider services, CancellationToken cancellationToken = default)
    {
        const int attempts = 15;

        for (var attempt = 1; ; attempt++)
        {
            try
            {
                await using var scope = services.CreateAsyncScope();
                var db = scope.ServiceProvider.GetRequiredService<PlanDbContext>();
                await db.Database.EnsureCreatedAsync(cancellationToken);
                return;
            }
            catch (Exception) when (attempt < attempts && !cancellationToken.IsCancellationRequested)
            {
                await Task.Delay(TimeSpan.FromSeconds(2), cancellationToken);
            }
        }
    }
}

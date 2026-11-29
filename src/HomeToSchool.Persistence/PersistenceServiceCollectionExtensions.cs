using HomeToSchool.Core.Storage;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Npgsql;

namespace HomeToSchool.Persistence;

public static class PersistenceServiceCollectionExtensions
{
    /// <summary>Stores planning runs in PostgreSQL. Without this, the API keeps them in memory.</summary>
    public static IServiceCollection AddPostgresPlanStore(this IServiceCollection services, string connectionString)
    {
        services.AddDbContext<PlanDbContext>(options => options.UseNpgsql(connectionString));
        services.AddScoped<IPlanStore, PostgresPlanStore>();
        services.AddSingleton(new SchemaMigrator(connectionString));
        return services;
    }

    /// <summary>
    /// Brings the database up to date. Call once at startup, before taking requests. The
    /// database may still be starting when the app does, so a failure to connect is retried
    /// for a short while. A script that fails is not retried: that needs a person.
    /// </summary>
    public static async Task InitialisePostgresPlanStoreAsync(this IServiceProvider services, CancellationToken cancellationToken = default)
    {
        const int attempts = 15;

        var migrator = services.GetRequiredService<SchemaMigrator>();
        var logger = services.GetRequiredService<ILoggerFactory>().CreateLogger("HomeToSchool.Persistence.SchemaMigrator");

        for (var attempt = 1; ; attempt++)
        {
            try
            {
                var applied = await migrator.MigrateAsync(cancellationToken);
                if (applied.Count == 0)
                {
                    logger.LogInformation("The database is up to date");
                }
                else
                {
                    logger.LogInformation("Brought the database up to date by running {Scripts}", string.Join(", ", applied));
                }

                return;
            }
            catch (Exception exception) when (IsNotReadyYet(exception) && attempt < attempts && !cancellationToken.IsCancellationRequested)
            {
                await Task.Delay(TimeSpan.FromSeconds(2), cancellationToken);
            }
        }
    }

    /// <summary>
    /// True for "could not reach the database" and "the database is still starting up".
    /// False for anything the database said about the SQL itself.
    /// </summary>
    private static bool IsNotReadyYet(Exception exception) => exception switch
    {
        PostgresException postgres => postgres.SqlState == PostgresErrorCodes.CannotConnectNow,
        NpgsqlException => true,
        _ => false,
    };
}

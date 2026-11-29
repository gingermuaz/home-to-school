using System.Globalization;
using Npgsql;

namespace HomeToSchool.Persistence;

/// <summary>
/// Brings the database up to date when the app starts. The scripts in the Migrations
/// folder are numbered, travel inside this assembly, and are run in order, each one
/// once and each in a transaction of its own. The schema_migrations table records
/// which have been run. A script that has been released is never edited: a change
/// to the database is always a new script with the next number.
/// </summary>
public sealed class SchemaMigrator(string connectionString)
{
    // Any number will do, as long as nothing else using the same database picks the same one.
    private const long LockKey = 4805117021;
    private const string ResourcePrefix = "Migrations/";

    /// <summary>Runs every script not yet run and returns their names, in the order they were run.</summary>
    public async Task<IReadOnlyList<string>> MigrateAsync(CancellationToken cancellationToken = default)
    {
        var scripts = Scripts();

        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync(cancellationToken);

        // Two copies of the app starting together must not both run the scripts. The second
        // waits here, then finds them all run. The lock goes when this connection closes.
        await ExecuteAsync(connection, null, $"SELECT pg_advisory_lock({LockKey.ToString(CultureInfo.InvariantCulture)})", cancellationToken);

        await ExecuteAsync(
            connection,
            null,
            """
            CREATE TABLE IF NOT EXISTS schema_migrations (
                version integer NOT NULL PRIMARY KEY,
                name text NOT NULL,
                applied_at timestamp with time zone NOT NULL DEFAULT now()
            )
            """,
            cancellationToken);

        var applied = new List<string>();
        foreach (var script in scripts)
        {
            if (await IsAppliedAsync(connection, script.Version, cancellationToken)) continue;

            // The script and the record that it ran succeed or fail together.
            await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
            await ExecuteAsync(connection, transaction, script.Sql, cancellationToken);

            await using (var record = new NpgsqlCommand("INSERT INTO schema_migrations (version, name) VALUES (@version, @name)", connection, transaction))
            {
                record.Parameters.AddWithValue("version", script.Version);
                record.Parameters.AddWithValue("name", script.Name);
                await record.ExecuteNonQueryAsync(cancellationToken);
            }

            await transaction.CommitAsync(cancellationToken);
            applied.Add(script.Name);
        }

        return applied;
    }

    private static async Task<bool> IsAppliedAsync(NpgsqlConnection connection, int version, CancellationToken cancellationToken)
    {
        await using var command = new NpgsqlCommand("SELECT EXISTS (SELECT 1 FROM schema_migrations WHERE version = @version)", connection);
        command.Parameters.AddWithValue("version", version);
        return await command.ExecuteScalarAsync(cancellationToken) is true;
    }

    private static async Task ExecuteAsync(NpgsqlConnection connection, NpgsqlTransaction? transaction, string sql, CancellationToken cancellationToken)
    {
        await using var command = new NpgsqlCommand(sql, connection, transaction);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    /// <summary>The scripts inside this assembly, lowest number first. Each is named like "002_create_stop_ticks".</summary>
    private static IReadOnlyList<Script> Scripts()
    {
        var assembly = typeof(SchemaMigrator).Assembly;
        var scripts = new List<Script>();

        foreach (var resource in assembly.GetManifestResourceNames())
        {
            if (!resource.StartsWith(ResourcePrefix, StringComparison.Ordinal) || !resource.EndsWith(".sql", StringComparison.Ordinal)) continue;

            var name = resource[ResourcePrefix.Length..^".sql".Length];
            var underscore = name.IndexOf('_');
            if (underscore <= 0 || !int.TryParse(name.AsSpan(0, underscore), NumberStyles.None, CultureInfo.InvariantCulture, out var version))
            {
                throw new InvalidOperationException($"The migration script '{name}' must start with its number and an underscore, like 003_add_something.");
            }

            using var stream = assembly.GetManifestResourceStream(resource)
                ?? throw new InvalidOperationException($"The migration script '{name}' could not be read.");
            using var reader = new StreamReader(stream);
            scripts.Add(new Script(version, name, reader.ReadToEnd()));
        }

        // Starting with no tables would be worse than not starting, so a build that lost its scripts stops here.
        if (scripts.Count == 0)
        {
            throw new InvalidOperationException("No migration scripts were found inside the assembly.");
        }

        var duplicate = scripts.GroupBy(script => script.Version).FirstOrDefault(group => group.Count() > 1);
        if (duplicate is not null)
        {
            throw new InvalidOperationException($"Two migration scripts share the number {duplicate.Key}.");
        }

        return scripts.OrderBy(script => script.Version).ToList();
    }

    private sealed record Script(int Version, string Name, string Sql);
}

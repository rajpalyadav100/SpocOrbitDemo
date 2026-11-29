using System.Reflection;
using SpocOrbit.Platform.Application.Ports.Out;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Logging;

namespace SpocOrbit.Platform.Infrastructure.PersistentAdapters.SqlServer.Migrations;

/// <summary>
/// A lightweight, dependency-free forward-only migrator (same idea as Evolve/DbUp).
/// It applies embedded <c>Scripts/SqlServer/V###__*.sql</c> scripts in order inside a transaction and
/// records each applied script in <c>schema_migrations</c> so it runs exactly once.
/// Scripts are split on <c>GO</c> lines and each batch is executed in order within the same transaction.
/// GAP-02: scripts are keyed and recorded by their full file name (not the version number), so two scripts that share a
/// version (V035, V036, V065, V076) are each applied once. They run in ordinal file-name order (uppercase before lowercase);
/// changing that comparer would reorder already-applied scripts.
/// </summary>
public sealed class SqlScriptMigrator : IDatabaseMigrator
{
    private const string ScriptPrefix = "SpocOrbit.Platform.Infrastructure.Scripts.SqlServer.";
    private readonly IDbConnectionFactory _connectionFactory;
    private readonly ILogger<SqlScriptMigrator> _logger;

    public SqlScriptMigrator(IDbConnectionFactory connectionFactory, ILogger<SqlScriptMigrator> logger)
    {
        _connectionFactory = connectionFactory;
        _logger = logger;
    }

    public async Task MigrateAsync(CancellationToken cancellationToken = default)
    {
        await using var connection = (SqlConnection)await _connectionFactory
            .CreateOpenConnectionAsync(cancellationToken).ConfigureAwait(false);

        await EnsureHistoryTableAsync(connection, cancellationToken).ConfigureAwait(false);
        var applied = await GetAppliedAsync(connection, cancellationToken).ConfigureAwait(false);

        foreach (var (name, sql) in LoadScripts())
        {
            if (applied.Contains(name))
            {
                continue;
            }

            _logger.LogInformation("Applying migration {Migration}", name);
            await using var tx = (SqlTransaction)await connection.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);
            try
            {
                foreach (var batch in SplitBatches(sql))
                {
                    await using var cmd = new SqlCommand(batch, connection, tx);
                    await cmd.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
                }

                await using (var record = new SqlCommand(
                    "INSERT INTO schema_migrations (script_name, applied_at) VALUES (@n, SYSDATETIMEOFFSET());", connection, tx))
                {
                    record.Parameters.Add(new SqlParameter("@n", System.Data.SqlDbType.NVarChar, 260) { Value = name });
                    await record.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
                }

                await tx.CommitAsync(cancellationToken).ConfigureAwait(false);
            }
            catch
            {
                await RollbackIfActiveAsync(tx, cancellationToken).ConfigureAwait(false);
                throw;
            }
        }

        _logger.LogInformation("Database migrations are up to date.");
    }

    /// <summary>
    /// GAP-02: rolls back only while the transaction is still open. Scripts with their own
    /// <c>BEGIN TRY … ROLLBACK; THROW</c> (V026, V028, V030 …) end the outer transaction on failure, so an unconditional
    /// rollback would throw "transaction has completed" and hide the script's real SQL error.
    /// </summary>
    private static async Task RollbackIfActiveAsync(SqlTransaction tx, CancellationToken ct)
    {
        if (tx.Connection is null)
        {
            return; // already rolled back by the script
        }

        try
        {
            await tx.RollbackAsync(ct).ConfigureAwait(false);
        }
        catch (InvalidOperationException)
        {
            // The server ended the transaction; keep the original exception.
        }
    }

    private static readonly System.Text.RegularExpressions.Regex GoSeparator = new(
        @"^[ \t]*GO[ \t]*(?:--[^\r\n]*)?\r?$", // \r?: .NET '$' does not match before '\r', so CRLF scripts need it
        System.Text.RegularExpressions.RegexOptions.Multiline
        | System.Text.RegularExpressions.RegexOptions.IgnoreCase
        | System.Text.RegularExpressions.RegexOptions.CultureInvariant);

    /// <summary>
    /// Splits a script on <c>GO</c> lines (a client-tool directive, not T-SQL) into executable batches.
    /// Scripts without <c>GO</c> yield a single batch.
    /// </summary>
    private static IEnumerable<string> SplitBatches(string sql) =>
        GoSeparator.Split(sql).Where(b => !string.IsNullOrWhiteSpace(b));

    private static async Task EnsureHistoryTableAsync(SqlConnection connection, CancellationToken ct)
    {
        const string sql = """
            IF OBJECT_ID(N'dbo.schema_migrations', N'U') IS NULL
            CREATE TABLE dbo.schema_migrations (
                script_name NVARCHAR(260)    NOT NULL PRIMARY KEY,
                applied_at  DATETIMEOFFSET(7) NOT NULL DEFAULT SYSDATETIMEOFFSET()
            );
            """;
        await using var cmd = new SqlCommand(sql, connection);
        await cmd.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
    }

    private static async Task<HashSet<string>> GetAppliedAsync(SqlConnection connection, CancellationToken ct)
    {
        var applied = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        await using var cmd = new SqlCommand("SELECT script_name FROM schema_migrations;", connection);
        await using var reader = await cmd.ExecuteReaderAsync(ct).ConfigureAwait(false);
        while (await reader.ReadAsync(ct).ConfigureAwait(false))
        {
            applied.Add(reader.GetString(0));
        }

        return applied;
    }

    private static IEnumerable<(string Name, string Sql)> LoadScripts()
    {
        var assembly = Assembly.GetExecutingAssembly();
        return assembly.GetManifestResourceNames()
            .Where(n => n.StartsWith(ScriptPrefix, StringComparison.Ordinal) && n.EndsWith(".sql", StringComparison.Ordinal))
            .OrderBy(n => n, StringComparer.Ordinal)
            .Select(n =>
            {
                using var stream = assembly.GetManifestResourceStream(n)!;
                using var sr = new StreamReader(stream);
                return (n.Replace(ScriptPrefix, string.Empty), sr.ReadToEnd());
            });
    }
}

using System.Diagnostics;
using Dapper;
using SpocOrbit.Platform.Application.Configuration;
using SpocOrbit.Platform.Application.Ports.Out;
using SpocOrbit.Platform.Domain.Exceptions;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Logging;

namespace SpocOrbit.Platform.Infrastructure.PersistentAdapters.SqlServer;

/// <summary>
/// Thin Dapper helper that all repositories build on. Centralises connection lifetime
/// so individual repositories only write SQL + parameters.
/// Queries may pass a <c>tag</c> (a stable query name) and a command timeout: tagged queries slower than
/// <see cref="ProblemsOptions.SlowQueryThresholdMs"/> are logged with the tag and duration only (never the SQL
/// parameters), and a timed-out query raises <see cref="ServiceBusyException"/> (HTTP 503).
/// </summary>
public sealed class DapperDataAccess
{
    private const int SqlTimeoutErrorNumber = -2;

    private readonly IDbConnectionFactory _connectionFactory;
    private readonly ProblemsOptions _options;
    private readonly ILogger<DapperDataAccess> _logger;

    public DapperDataAccess(IDbConnectionFactory connectionFactory, ProblemsOptions options, ILogger<DapperDataAccess> logger)
    {
        _connectionFactory = connectionFactory;
        _options = options;
        _logger = logger;
    }

    public Task<IReadOnlyList<T>> QueryAsync<T>(string sql, object? param = null, CancellationToken ct = default,
        string? tag = null, int? timeoutSeconds = null) =>
        RunAsync(tag, async () =>
        {
            await using var connection = await _connectionFactory.CreateOpenConnectionAsync(ct).ConfigureAwait(false);
            var command = new CommandDefinition(sql, param, commandTimeout: timeoutSeconds, cancellationToken: ct);
            var rows = await connection.QueryAsync<T>(command).ConfigureAwait(false);
            return (IReadOnlyList<T>)rows.AsList();
        }, timeoutSeconds);

    public Task<T?> QuerySingleOrDefaultAsync<T>(string sql, object? param = null, CancellationToken ct = default,
        string? tag = null, int? timeoutSeconds = null) =>
        RunAsync(tag, async () =>
        {
            await using var connection = await _connectionFactory.CreateOpenConnectionAsync(ct).ConfigureAwait(false);
            var command = new CommandDefinition(sql, param, commandTimeout: timeoutSeconds, cancellationToken: ct);
            return await connection.QuerySingleOrDefaultAsync<T>(command).ConfigureAwait(false);
        }, timeoutSeconds);

    public Task<int> ExecuteAsync(string sql, object? param = null, CancellationToken ct = default,
        string? tag = null, int? timeoutSeconds = null) =>
        RunAsync(tag, async () =>
        {
            await using var connection = await _connectionFactory.CreateOpenConnectionAsync(ct).ConfigureAwait(false);
            var command = new CommandDefinition(sql, param, commandTimeout: timeoutSeconds, cancellationToken: ct);
            return await connection.ExecuteAsync(command).ConfigureAwait(false);
        }, timeoutSeconds);

    private async Task<TResult> RunAsync<TResult>(string? tag, Func<Task<TResult>> run, int? timeoutSeconds)
    {
        var sw = Stopwatch.StartNew();
        try
        {
            return await run().ConfigureAwait(false);
        }
        catch (SqlException ex) when (ex.Number == SqlTimeoutErrorNumber && timeoutSeconds is not null)
        {
            _logger.LogWarning("QueryTimeout {QueryTag} exceeded {TimeoutSeconds}s", tag ?? "untagged", timeoutSeconds);
            throw new ServiceBusyException("The request took too long. Narrow the filters and try again.");
        }
        finally
        {
            sw.Stop();
            if (tag is not null && sw.ElapsedMilliseconds > _options.SlowQueryThresholdMs)
            {
                // Tag + duration only: parameters can carry URLs/search text, so they are never logged.
                _logger.LogWarning("SlowQuery {QueryTag} took {DurationMs}ms", tag, sw.ElapsedMilliseconds);
            }
        }
    }
}

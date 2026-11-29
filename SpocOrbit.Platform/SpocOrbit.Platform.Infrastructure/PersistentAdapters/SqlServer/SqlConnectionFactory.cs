using System.Data.Common;
using SpocOrbit.Platform.Application.Ports.Out;
using SpocOrbit.Platform.Infrastructure.Common.Configuration;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Options;

namespace SpocOrbit.Platform.Infrastructure.PersistentAdapters.SqlServer;

/// <summary>Opens SQL Server connections via Microsoft.Data.SqlClient for Dapper-based repositories.</summary>
public sealed class SqlConnectionFactory : IDbConnectionFactory
{
    private readonly string _connectionString;

    public SqlConnectionFactory(IOptions<DatabaseOptions> options)
        => _connectionString = options.Value.ConnectionString;

    public async Task<DbConnection> CreateOpenConnectionAsync(CancellationToken cancellationToken = default)
    {
        var connection = new SqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken).ConfigureAwait(false);
        return connection;
    }
}

using System.Data.Common;

namespace SpocOrbit.Platform.Application.Ports.Out;

/// <summary>
/// Creates open ADO.NET connections to SQL Server. Implemented in Infrastructure with Microsoft.Data.SqlClient;
/// repositories use Dapper over the returned connection.
/// </summary>
public interface IDbConnectionFactory
{
    Task<DbConnection> CreateOpenConnectionAsync(CancellationToken cancellationToken = default);
}

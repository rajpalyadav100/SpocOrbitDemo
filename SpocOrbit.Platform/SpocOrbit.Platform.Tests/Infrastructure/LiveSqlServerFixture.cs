using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using SpocOrbit.Platform.Application.Configuration;
using SpocOrbit.Platform.Infrastructure.Common.Configuration;
using SpocOrbit.Platform.Infrastructure.PersistentAdapters.SqlServer;
using SpocOrbit.Platform.Infrastructure.PersistentAdapters.SqlServer.Migrations;
using SpocOrbit.Platform.Infrastructure.Repositories;
using Xunit;

namespace SpocOrbit.Platform.Tests.Infrastructure;

/// <summary>
/// A <see cref="FactAttribute"/> for tests that need a real SQL Server. They are skipped (reported as skipped, not passed) unless the environment variable
/// <see cref="LiveSqlServerFixture.EnvironmentVariable"/> holds a connection string to a server where the caller may create databases, for example
/// <c>Server=.\SQLEXPRESS;Trusted_Connection=True;Encrypt=True;TrustServerCertificate=True</c>. The database name in the string is ignored.
/// </summary>
public sealed class SqlServerFactAttribute : FactAttribute
{
    public SqlServerFactAttribute()
    {
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(LiveSqlServerFixture.EnvironmentVariable)))
        {
            Skip = $"Live SQL Server test: set {LiveSqlServerFixture.EnvironmentVariable} to run it.";
        }
    }
}

/// <summary>A tenant graph (organization, website, completed crawl job and audit snapshot) as the report tables' foreign keys require.</summary>
public sealed record SeededTenant(Guid OrganizationId, Guid WebsiteId, Guid CrawlJobId, Guid SnapshotId);

/// <summary>
/// Creates a throwaway database named <c>spocorbit_it_*</c> on the server of <see cref="EnvironmentVariable"/>, applies every embedded migration with the real
/// <see cref="SqlScriptMigrator"/>, exposes the real repositories, and drops the database afterwards. It never touches any other database.
/// </summary>
public sealed class LiveSqlServerFixture : IAsyncLifetime
{
    public const string EnvironmentVariable = "SPOCORBIT_TEST_SQLSERVER";

    private string? _masterConnection;

    public bool Enabled { get; private set; }
    public string DatabaseName { get; private set; } = string.Empty;
    public string ConnectionString { get; private set; } = string.Empty;
    public OnPageReportRepository Reports { get; private set; } = null!;
    public OnPageReportExportRepository Exports { get; private set; } = null!;

    /// <summary>DG-GAP-04B: the real crawl job repository (atomic claim, lease checks, unique-index conflicts).</summary>
    public CrawlJobRepository CrawlJobs { get; private set; } = null!;

    /// <summary>DG-GAP-04B: the real SEO finding repository (MERGE upsert on <c>(website_id, fingerprint)</c>).</summary>
    public SeoFindingRepository SeoFindings { get; private set; } = null!;

    /// <summary>GAP-11: the real crawl run repository (owner-guarded reset, job detail with the issue count).</summary>
    public CrawlRunRepository CrawlRuns { get; private set; } = null!;

    /// <summary>GAP-25: the real shared host rate gate (atomic slot reservation and stale-slot cleanup on crawl_host_rate_slots).</summary>
    public HostRateGateRepository HostRateGate { get; private set; } = null!;

    public async Task InitializeAsync()
    {
        var server = Environment.GetEnvironmentVariable(EnvironmentVariable);
        if (string.IsNullOrWhiteSpace(server)) return;

        var builder = new SqlConnectionStringBuilder(server) { InitialCatalog = "master" };
        _masterConnection = builder.ConnectionString;
        DatabaseName = "spocorbit_it_" + Guid.NewGuid().ToString("N")[..12];
        await ExecuteOnMasterAsync($"CREATE DATABASE [{DatabaseName}]");

        builder.InitialCatalog = DatabaseName;
        ConnectionString = builder.ConnectionString;
        Enabled = true;

        var factory = new SqlConnectionFactory(Options.Create(new DatabaseOptions { ConnectionString = ConnectionString }));
        await new SqlScriptMigrator(factory, NullLogger<SqlScriptMigrator>.Instance).MigrateAsync();

        var db = new DapperDataAccess(factory, new ProblemsOptions(), NullLogger<DapperDataAccess>.Instance);
        Reports = new OnPageReportRepository(db);
        Exports = new OnPageReportExportRepository(db);
        CrawlJobs = new CrawlJobRepository(db);
        SeoFindings = new SeoFindingRepository(db);
        CrawlRuns = new CrawlRunRepository(db);
        HostRateGate = new HostRateGateRepository(db);
    }

    public async Task DisposeAsync()
    {
        if (_masterConnection is null || string.IsNullOrEmpty(DatabaseName)) return;
        SqlConnection.ClearAllPools();
        await ExecuteOnMasterAsync($"IF DB_ID(N'{DatabaseName}') IS NOT NULL BEGIN ALTER DATABASE [{DatabaseName}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE [{DatabaseName}]; END");
    }

    private async Task ExecuteOnMasterAsync(string sql)
    {
        await using var connection = new SqlConnection(_masterConnection);
        await connection.OpenAsync();
        await using var command = new SqlCommand(sql, connection) { CommandTimeout = 120 };
        await command.ExecuteNonQueryAsync();
    }

    /// <summary>Runs raw SQL against the throwaway database (test setup and assertions only).</summary>
    public async Task<int> ExecuteAsync(string sql, params (string Name, object? Value)[] args)
    {
        await using var connection = new SqlConnection(ConnectionString);
        await connection.OpenAsync();
        await using var command = new SqlCommand(sql, connection);
        foreach (var (name, value) in args) command.Parameters.AddWithValue(name, value ?? DBNull.Value);
        return await command.ExecuteNonQueryAsync();
    }

    public async Task<T?> ScalarAsync<T>(string sql, params (string Name, object? Value)[] args)
    {
        await using var connection = new SqlConnection(ConnectionString);
        await connection.OpenAsync();
        await using var command = new SqlCommand(sql, connection);
        foreach (var (name, value) in args) command.Parameters.AddWithValue(name, value ?? DBNull.Value);
        var result = await command.ExecuteScalarAsync();
        return result is null or DBNull ? default : (T)Convert.ChangeType(result, Nullable.GetUnderlyingType(typeof(T)) ?? typeof(T));
    }

    /// <summary>A new tenant with the parent rows the on-page report tables reference (so the real foreign keys are enforced in every test).</summary>
    public async Task<SeededTenant> SeedTenantAsync()
    {
        var t = new SeededTenant(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());
        await ExecuteAsync(
            """
            INSERT INTO dbo.organizations (id, name, slug) VALUES (@org, N'IT organization', @slug);
            INSERT INTO dbo.websites (id, organization_id, name, url) VALUES (@site, @org, N'IT site', @url);
            INSERT INTO dbo.crawl_jobs (id, website_id, organization_id, status) VALUES (@job, @site, @org, 2);
            INSERT INTO dbo.seo_audit_snapshots (id, organization_id, website_id, crawl_job_id, audit_status) VALUES (@snap, @org, @site, @job, N'Completed');
            """,
            ("@org", t.OrganizationId), ("@site", t.WebsiteId), ("@job", t.CrawlJobId), ("@snap", t.SnapshotId),
            ("@slug", "it-" + t.OrganizationId.ToString("N")), ("@url", $"https://it-{t.WebsiteId:N}.example.com"));
        return t;
    }
}

[CollectionDefinition(Name)]
public sealed class LiveSqlServerCollection : ICollectionFixture<LiveSqlServerFixture>
{
    public const string Name = "Live SQL Server";
}

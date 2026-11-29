using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using SpocOrbit.Platform.Infrastructure.Common.Configuration;
using SpocOrbit.Platform.Infrastructure.PersistentAdapters.SqlServer;
using SpocOrbit.Platform.Infrastructure.PersistentAdapters.SqlServer.Migrations;
using Xunit;

namespace SpocOrbit.Platform.Tests.Infrastructure;

/// <summary>
/// GAP-02 against a real SQL Server (skipped unless SPOCORBIT_TEST_SQLSERVER is set). The fixture migrates a clean database
/// from V001 to the latest script, so the duplicate-version scripts and the GO / nested-transaction scripts (V024, V026) run there.
/// This test checks that every embedded script was recorded once and that a second run applies nothing.
/// </summary>
[Collection(LiveSqlServerCollection.Name)]
public sealed class SqlServerMigrationsLiveSqlTests
{
    private const string ScriptPrefix = "SpocOrbit.Platform.Infrastructure.Scripts.SqlServer.";
    private readonly LiveSqlServerFixture _db;

    public SqlServerMigrationsLiveSqlTests(LiveSqlServerFixture db) => _db = db;

    [SqlServerFact]
    public async Task MigrateAsync_OnCleanDatabase_RecordsEveryScriptOnce_AndSecondRunAppliesNothing()
    {
        var embedded = typeof(SqlScriptMigrator).Assembly.GetManifestResourceNames()
            .Count(n => n.StartsWith(ScriptPrefix, StringComparison.Ordinal) && n.EndsWith(".sql", StringComparison.Ordinal));
        const string countSql = "SELECT COUNT(*) FROM dbo.schema_migrations;";
        const string lastAppliedSql = "SELECT CONVERT(NVARCHAR(40), MAX(applied_at), 127) FROM dbo.schema_migrations;";

        (await _db.ScalarAsync<int>(countSql)).Should().Be(embedded);
        (await _db.ScalarAsync<int>("SELECT COUNT(*) FROM dbo.schema_migrations WHERE script_name LIKE N'V035[_][_]%' OR script_name LIKE N'V036[_][_]%' OR script_name LIKE N'V065[_][_]%' OR script_name LIKE N'V076[_][_]%';"))
            .Should().Be(8, "both scripts of each duplicate version are applied and recorded by full name");
        var lastApplied = await _db.ScalarAsync<string>(lastAppliedSql);

        var factory = new SqlConnectionFactory(Options.Create(new DatabaseOptions { ConnectionString = _db.ConnectionString }));
        await new SqlScriptMigrator(factory, NullLogger<SqlScriptMigrator>.Instance).MigrateAsync();

        (await _db.ScalarAsync<int>(countSql)).Should().Be(embedded);
        (await _db.ScalarAsync<string>(lastAppliedSql)).Should().Be(lastApplied, "no script is applied twice");
    }
}

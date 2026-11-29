using System.Text.RegularExpressions;
using SpocOrbit.Platform.Infrastructure.PersistentAdapters.SqlServer.Migrations;
using FluentAssertions;
using Xunit;

namespace SpocOrbit.Platform.Tests.Infrastructure;

/// <summary>
/// DG-ON-002: static checks on the V027 migration script (no SQL Server needed). Applying it to a real database and the
/// rollback plan are covered by the deployment notes, not by unit tests.
/// </summary>
public sealed class CrawlConfigurationMigrationTests
{
    private const string Resource = "SpocOrbit.Platform.Infrastructure.Scripts.SqlServer.V027__crawl_configuration_extend.sql";

    private static string Script()
    {
        var assembly = typeof(SqlScriptMigrator).Assembly;
        using var stream = assembly.GetManifestResourceStream(Resource);
        stream.Should().NotBeNull("V027 must be embedded so the migrator applies it");
        return new StreamReader(stream!).ReadToEnd();
    }

    [Fact]
    public void V027_IsAdditiveAndIdempotent_AndCompatibleWithTheMigratorSplitter()
    {
        var sql = Script();

        // Idempotent: every column add is guarded, and no applied table is dropped or rewritten.
        Regex.Matches(sql, @"ALTER TABLE dbo\.\w+ ADD (?!CONSTRAINT)\w+").Count
            .Should().Be(Regex.Matches(sql, @"IF COL_LENGTH\(").Count);
        sql.Should().NotContainEquivalentOf("DROP TABLE").And.NotContainEquivalentOf("DROP COLUMN");

        // The migrator splits on GO lines and runs one transaction per script.
        Regex.IsMatch(sql, @"^\s*GO\s*$", RegexOptions.Multiline | RegexOptions.IgnoreCase).Should().BeFalse();
    }

    [Fact]
    public void V027_ProtectsConfigurationLimitsAndJson_AndAddsTheRunSnapshotColumns()
    {
        var sql = Script();

        sql.Should().Contain("CK_seo_audit_configurations_limits")
            .And.Contain("ISJSON(seed_urls_json)")
            .And.Contain("ISJSON(allowed_domains_json)")
            .And.Contain("options_json")
            .And.Contain("heartbeat_at");
    }
}

using System.Text.RegularExpressions;
using FluentAssertions;
using SpocOrbit.Platform.Infrastructure.PersistentAdapters.SqlServer.Migrations;
using Xunit;

namespace SpocOrbit.Platform.Tests.Infrastructure;

/// <summary>DG-ON-013 Flow 2: static checks on V048 (schedules, notification preferences, retention) - no SQL Server needed.</summary>
public sealed class AuditRetentionMigrationTests
{
    private const string Name = "V048__audit_scheduling_notifications_retention.sql";

    private static string Script()
    {
        using var stream = typeof(SqlScriptMigrator).Assembly.GetManifestResourceStream($"SpocOrbit.Platform.Infrastructure.Scripts.SqlServer.{Name}");
        stream.Should().NotBeNull($"{Name} must be embedded so the migrator applies it");
        return new StreamReader(stream!).ReadToEnd();
    }

    [Fact]
    public void V048_IsAdditiveAndGuardsEveryColumnAndTable()
    {
        var sql = Script();

        sql.Should().NotContainEquivalentOf("DROP TABLE").And.NotContainEquivalentOf("DROP COLUMN").And.NotContainEquivalentOf("DELETE FROM");
        Regex.Matches(sql, @"ALTER TABLE dbo\.\w+ ADD (?!CONSTRAINT)", RegexOptions.IgnoreCase).Count
            .Should().Be(Regex.Matches(sql, @"COL_LENGTH\(", RegexOptions.IgnoreCase).Count, "every added column is guarded by COL_LENGTH");
        foreach (var table in new[] { "seo_audit_retention_policies", "seo_audit_retention_policy_events", "seo_audit_cleanup_runs", "seo_audit_snapshot_archives" })
        {
            sql.Should().Contain($"IF OBJECT_ID(N'dbo.{table}', N'U') IS NULL");
        }
    }

    [Fact]
    public void V048_KeepsSnapshotsImmutableAndRunsIdempotent()
    {
        var sql = Script();

        sql.Should().NotContain("ALTER TRIGGER").And.NotContain("DROP TRIGGER", "snapshots are archived through a side table, never updated");
        sql.Should().Contain("trg_seo_audit_retention_policy_events_append_only"); // policy changes are auditable
        sql.Should().Contain("UX_seo_audit_cleanup_runs_key");                      // one cleanup run per policy and day
        sql.Should().Contain("UX_seo_audit_retention_policies_org").And.Contain("UX_seo_audit_retention_policies_website");
    }
}

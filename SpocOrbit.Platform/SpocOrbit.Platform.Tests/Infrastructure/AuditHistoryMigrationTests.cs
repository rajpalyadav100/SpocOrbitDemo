using System.Text.RegularExpressions;
using FluentAssertions;
using SpocOrbit.Platform.Infrastructure.PersistentAdapters.SqlServer.Migrations;
using Xunit;

namespace SpocOrbit.Platform.Tests.Infrastructure;

/// <summary>DG-ON-013 Flow 1: static checks on V047 (snapshot issues, lifecycle, comparisons) - no SQL Server needed.</summary>
public sealed class AuditHistoryMigrationTests
{
    private const string Name = "V047__audit_history_lifecycle.sql";

    private static string Script()
    {
        using var stream = typeof(SqlScriptMigrator).Assembly.GetManifestResourceStream($"SpocOrbit.Platform.Infrastructure.Scripts.SqlServer.{Name}");
        stream.Should().NotBeNull($"{Name} must be embedded so the migrator applies it");
        return new StreamReader(stream!).ReadToEnd();
    }

    [Fact]
    public void V047_IsAdditiveIdempotentAndNeverDestroysHistory()
    {
        var sql = Script();

        sql.Should().NotContainEquivalentOf("DROP TABLE").And.NotContainEquivalentOf("DELETE FROM").And.NotContainEquivalentOf("ON DELETE CASCADE");
        Regex.Matches(sql, @"ALTER TABLE", RegexOptions.IgnoreCase).Count.Should().Be(1, "only rule_set_version is added to the V044 table");
        sql.Should().Contain("COL_LENGTH(N'dbo.seo_audit_snapshots', N'rule_set_version') IS NULL");
        foreach (var table in new[] { "seo_audit_snapshot_issues", "seo_issue_lifecycle_state", "seo_issue_lifecycle_events", "seo_audit_snapshot_comparisons" })
        {
            sql.Should().Contain($"IF OBJECT_ID(N'dbo.{table}', N'U') IS NULL");
        }
    }

    [Fact]
    public void V047_EnforcesImmutabilityOwnershipAndDeduplication()
    {
        var sql = Script();

        sql.Should().Contain("trg_seo_audit_snapshots_immutable").And.Contain("trg_seo_audit_snapshot_issues_immutable")
            .And.Contain("trg_seo_issue_lifecycle_events_append_only");
        sql.Should().Contain("UX_seo_audit_snapshot_issues_snapshot_fp");   // one row per fingerprint per snapshot
        sql.Should().Contain("UX_seo_issue_lifecycle_state_fp");            // one lifecycle state per website and fingerprint
        sql.Should().Contain("UX_seo_issue_lifecycle_events_job");          // a re-run never records the same transition twice
        sql.Should().Contain("UX_seo_audit_snapshot_comparisons_pair");     // one stored comparison per snapshot pair
        Regex.Matches(sql, @"organization_id\s+UNIQUEIDENTIFIER\s+NOT NULL").Count.Should().Be(4, "every new table carries the tenant");
    }
}

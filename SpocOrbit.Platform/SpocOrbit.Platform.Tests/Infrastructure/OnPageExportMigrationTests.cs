using System.Text.RegularExpressions;
using FluentAssertions;
using SpocOrbit.Platform.Infrastructure.PersistentAdapters.SqlServer.Migrations;
using Xunit;

namespace SpocOrbit.Platform.Tests.Infrastructure;

/// <summary>DG-ON-014 Flow 2: static checks on V050 (export jobs, cleanup runs, plan feature) - no SQL Server needed.</summary>
public sealed class OnPageExportMigrationTests
{
    private const string Name = "V050__onpage_report_exports.sql";

    private static string Script()
    {
        using var stream = typeof(SqlScriptMigrator).Assembly.GetManifestResourceStream($"SpocOrbit.Platform.Infrastructure.Scripts.SqlServer.{Name}");
        stream.Should().NotBeNull($"{Name} must be embedded so the migrator applies it");
        return new StreamReader(stream!).ReadToEnd();
    }

    [Fact]
    public void V050_IsAdditiveAndGuardsEveryTableAndIndex()
    {
        var sql = Script();

        sql.Should().NotContainEquivalentOf("DROP TABLE").And.NotContainEquivalentOf("DROP COLUMN").And.NotContainEquivalentOf("DELETE FROM").And.NotContainEquivalentOf("ALTER TABLE");
        foreach (var table in new[] { "onpage_report_exports", "onpage_report_cleanup_runs" })
        {
            sql.Should().Contain($"IF OBJECT_ID(N'dbo.{table}', N'U') IS NULL");
        }
        Regex.Matches(sql, @"CREATE (UNIQUE )?INDEX", RegexOptions.IgnoreCase).Count
            .Should().Be(Regex.Matches(sql, @"IF NOT EXISTS \(SELECT 1 FROM sys\.indexes", RegexOptions.IgnoreCase).Count, "every index is guarded so the script can run twice");
    }

    [Fact]
    public void V050_EnforcesIdempotencyAndNoDuplicateActiveExport_AndSeedsWithoutOverwriting()
    {
        var sql = Script();

        sql.Should().Contain("ux_onpage_report_exports_idempotency").And.Contain("WHERE idempotency_key IS NOT NULL");
        sql.Should().Contain("ux_onpage_report_exports_active").And.Contain("(report_id, format, dataset)").And.Contain("status IN (N'Queued', N'Processing', N'Finalizing')");
        sql.Should().Contain("UX_onpage_report_cleanup_runs_key").And.Contain("(organization_id, idempotency_key)");
        sql.Should().Contain("onpage_report_exports_per_month").And.Contain("WHEN NOT MATCHED THEN").And.NotContain("WHEN MATCHED");
        sql.Should().Contain("REFERENCES dbo.onpage_reports (id)", "exports belong to a report; nothing cascades, so reports and snapshots are never deleted with a file");
        sql.Should().NotContainEquivalentOf("ON DELETE CASCADE");
    }
}

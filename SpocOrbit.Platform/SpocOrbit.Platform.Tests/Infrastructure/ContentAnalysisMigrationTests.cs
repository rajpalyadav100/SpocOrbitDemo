using System.Text.RegularExpressions;
using SpocOrbit.Platform.Infrastructure.PersistentAdapters.SqlServer.Migrations;
using FluentAssertions;
using Xunit;

namespace SpocOrbit.Platform.Tests.Infrastructure;

/// <summary>DG-ON-006: static checks on V035 (content analysis columns, run queue, duplicate prevention) - no SQL Server needed.</summary>
public sealed class ContentAnalysisMigrationTests
{
    private static string Script(string name)
    {
        using var stream = typeof(SqlScriptMigrator).Assembly.GetManifestResourceStream($"SpocOrbit.Platform.Infrastructure.Scripts.SqlServer.{name}");
        stream.Should().NotBeNull($"{name} must be embedded so the migrator applies it");
        return new StreamReader(stream!).ReadToEnd();
    }

    [Fact]
    public void V035_IsAdditiveIdempotentAndMigratorCompatible_AndLeavesV034Untouched()
    {
        var sql = Script("V035__content_analysis.sql");

        // GAP-13: "DELETE FROM", not "DELETE ": the applied V035 has a legitimate ON DELETE CASCADE website foreign key.
        sql.Should().NotContainEquivalentOf("DROP ").And.NotContainEquivalentOf("DELETE FROM").And.NotContainEquivalentOf("UPDATE ");
        Regex.IsMatch(sql, @"^\s*GO\s*$", RegexOptions.Multiline | RegexOptions.IgnoreCase).Should().BeFalse();
        sql.Should().Contain("IF COL_LENGTH(N'dbo.seo_page_content_analysis', N'content_type') IS NULL")
            .And.Contain("IF COL_LENGTH(N'dbo.seo_page_content_analysis', N'similarity_group_id') IS NULL")
            .And.Contain("IF COL_LENGTH(N'dbo.seo_page_content_analysis', N'quality_score') IS NULL")
            .And.Contain("IF OBJECT_ID(N'dbo.seo_content_analysis_runs', N'U') IS NULL");
    }

    [Fact]
    public void V035_PreventsDuplicateActiveRuns_ScopesByTenant_AndStoresNoRawContent()
    {
        var sql = Script("V035__content_analysis.sql");

        sql.Should().Contain("UX_seo_content_analysis_runs_active_job").And.Contain("WHERE status IN (N'Pending', N'Running')")
            .And.Contain("FK_seo_content_analysis_runs_org").And.Contain("FK_seo_content_analysis_runs_website").And.Contain("FK_seo_content_analysis_runs_job")
            .And.Contain("CK_seo_content_analysis_runs_status").And.Contain("ISJSON(results_json) = 1")
            .And.Contain("IX_seo_page_content_analysis_org_website_job");
        sql.Should().NotContainEquivalentOf("raw_html").And.NotContainEquivalentOf("main_content_text");

        // The per-page uniqueness that makes reprocessing idempotent comes from V034 and must still be there.
        Script("V034__SEO_PageContentAnalysis_SQL_Server.sql").Should().Contain("UX_seo_page_content_analysis_page_version");
    }
}

using System.Text.RegularExpressions;
using FluentAssertions;
using SpocOrbit.Platform.Infrastructure.PersistentAdapters.SqlServer.Migrations;
using Xunit;

namespace SpocOrbit.Platform.Tests.Infrastructure;

/// <summary>DG-ON-007: static checks on V036 (run queue, duplicate-occurrence prevention, historical retention) - no SQL Server needed.</summary>
public sealed class LinksImagesMigrationTests
{
    private static string Script(string name)
    {
        using var stream = typeof(SqlScriptMigrator).Assembly.GetManifestResourceStream($"SpocOrbit.Platform.Infrastructure.Scripts.SqlServer.{name}");
        stream.Should().NotBeNull($"{name} must be embedded so the migrator applies it");
        return new StreamReader(stream!).ReadToEnd();
    }

    [Fact]
    public void V036_IsAdditiveIdempotentAndMigratorCompatible_AndNeverCascadesHistoricalData()
    {
        var sql = Script("V036__links_images_analysis.sql");

        sql.Should().NotContainEquivalentOf("DROP ").And.NotContainEquivalentOf("DELETE ").And.NotContainEquivalentOf("UPDATE ").And.NotContainEquivalentOf("CASCADE");
        Regex.IsMatch(sql, @"^\s*GO\s*$", RegexOptions.Multiline | RegexOptions.IgnoreCase).Should().BeFalse();
        sql.Should().Contain("IF OBJECT_ID(N'dbo.seo_link_image_runs', N'U') IS NULL").And.Contain("IF NOT EXISTS (SELECT 1 FROM sys.indexes");
    }

    [Fact]
    public void V036_PreventsDuplicateRunsAndOccurrences_ScopesRunsByTenant_AndLeavesV035Untouched()
    {
        var sql = Script("V036__links_images_analysis.sql");

        sql.Should().Contain("UX_seo_link_image_runs_active_job").And.Contain("WHERE status IN (N'Pending', N'Running')")
            .And.Contain("FK_seo_link_image_runs_org").And.Contain("FK_seo_link_image_runs_website").And.Contain("FK_seo_link_image_runs_job")
            .And.Contain("ISJSON(results_json) = 1")
            .And.Contain("UX_seo_page_links_job_occurrence").And.Contain("UX_seo_page_images_job_occurrence");
        sql.Should().NotContainEquivalentOf("raw_html");

        // The tables themselves still come from the unchanged DG-ON-007 schema script.
        var schema = Script("V035__Links_Images_Schema_SQL_Server.sql");
        schema.Should().Contain("CREATE TABLE dbo.seo_page_links").And.Contain("CREATE TABLE dbo.seo_page_images");
    }
}

using System.Text.RegularExpressions;
using FluentAssertions;
using SpocOrbit.Platform.Infrastructure.PersistentAdapters.SqlServer.Migrations;
using Xunit;

namespace SpocOrbit.Platform.Tests.Infrastructure;

/// <summary>BE-ON-008: static checks on V037 (run queue, columns the V036 sitemap tables lack, historical retention) - no SQL Server needed.</summary>
public sealed class SitemapMigrationTests
{
    private static string Script(string name)
    {
        using var stream = typeof(SqlScriptMigrator).Assembly.GetManifestResourceStream($"SpocOrbit.Platform.Infrastructure.Scripts.SqlServer.{name}");
        stream.Should().NotBeNull($"{name} must be embedded so the migrator applies it");
        return new StreamReader(stream!).ReadToEnd();
    }

    [Fact]
    public void V037_IsAdditiveIdempotentAndMigratorCompatible_AndNeverCascadesOrDeletesHistoricalData()
    {
        var sql = Script("V037__sitemap_audit_processing.sql");

        sql.Should().NotContainEquivalentOf("DELETE ").And.NotContainEquivalentOf("TRUNCATE").And.NotContainEquivalentOf("ON DELETE CASCADE")
            .And.NotContainEquivalentOf("DROP TABLE dbo.seo_sitemap_audits").And.NotContainEquivalentOf("DROP TABLE dbo.seo_sitemap_urls");
        Regex.IsMatch(sql, @"^\s*GO\s*$", RegexOptions.Multiline | RegexOptions.IgnoreCase).Should().BeFalse();
        Regex.Matches(sql, @"ALTER TABLE dbo\.seo_sitemap_(audits|urls) ADD ").Count.Should().BeGreaterThan(0);
        Regex.Matches(sql, @"IF COL_LENGTH\(").Count.Should().Be(Regex.Matches(sql, @"ALTER TABLE dbo\.seo_sitemap_(audits|urls) ADD ").Count, "every added column is guarded");
        sql.Should().Contain("IF OBJECT_ID(N'dbo.seo_sitemap_runs', N'U') IS NULL");
    }

    [Fact]
    public void V037_AddsTheRunQueueWithOneActiveRunPerAudit_AndTheColumnsNeededForNestingAndComparison()
    {
        var sql = Script("V037__sitemap_audit_processing.sql");

        sql.Should().Contain("UX_seo_sitemap_runs_active_job").And.Contain("WHERE status IN (N'Pending', N'Running')")
            .And.Contain("FK_seo_sitemap_runs_org").And.Contain("FK_seo_sitemap_runs_website").And.Contain("FK_seo_sitemap_runs_job")
            .And.Contain("ISJSON(results_json) = 1")
            .And.Contain("parent_sitemap_audit_id").And.Contain("FK_seo_sitemap_audits_parent").And.Contain("discovery_source").And.Contain("validation_status")
            .And.Contain("normalized_url").And.Contain("canonical_match_status").And.Contain("is_found_in_crawl").And.Contain("issue_count")
            .And.Contain("CK_seo_sitemap_urls_validation_status_v2").And.Contain("N'Warning'");

        // The tables themselves still come from the unchanged V036 script (unique per crawl job / sitemap and URL hash).
        var schema = Script("V036__Sitemap_Analysis_SQL_Server_Schema.sql");
        schema.Should().Contain("CREATE TABLE dbo.seo_sitemap_audits").And.Contain("CREATE TABLE dbo.seo_sitemap_urls")
            .And.Contain("UX_seo_sitemap_audits_crawl_sitemap").And.Contain("UX_seo_sitemap_urls_audit_loc_hash");
    }
}

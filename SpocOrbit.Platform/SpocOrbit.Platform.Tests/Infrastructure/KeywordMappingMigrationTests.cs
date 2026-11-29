using System.Text.RegularExpressions;
using SpocOrbit.Platform.Infrastructure.PersistentAdapters.SqlServer.Migrations;
using FluentAssertions;
using Xunit;

namespace SpocOrbit.Platform.Tests.Infrastructure;

/// <summary>BE-ON-010: static checks on V039 (keyword library, mappings, candidates, run queue, history) - no SQL Server needed.</summary>
public sealed class KeywordMappingMigrationTests
{
    private const string Name = "V039__keyword_mapping_cannibalization.sql";

    private static string Script()
    {
        using var stream = typeof(SqlScriptMigrator).Assembly.GetManifestResourceStream($"SpocOrbit.Platform.Infrastructure.Scripts.SqlServer.{Name}");
        stream.Should().NotBeNull($"{Name} must be embedded so the migrator applies it");
        return new StreamReader(stream!).ReadToEnd();
    }

    [Fact]
    public void V039_IsAdditiveIdempotentAndMigratorCompatible()
    {
        var sql = Script();

        sql.Should().NotContainEquivalentOf("DROP ").And.NotContainEquivalentOf("DELETE ").And.NotContainEquivalentOf("UPDATE ");
        Regex.IsMatch(sql, @"^\s*GO\s*$", RegexOptions.Multiline | RegexOptions.IgnoreCase).Should().BeFalse();
        foreach (var table in new[] { "seo_keywords", "seo_page_keyword_mappings", "seo_keyword_mapping_history", "seo_keyword_cannibalization",
                     "seo_keyword_cannibalization_history", "seo_cannibalization_runs" })
        {
            sql.Should().Contain($"IF OBJECT_ID(N'dbo.{table}', N'U') IS NULL");
        }
        sql.Should().NotContainEquivalentOf("rank_track", "no second rank-tracking store is created");
    }

    [Fact]
    public void V039_EnforcesMappingRulesAndTenantScoping()
    {
        var sql = Script();

        sql.Should().Contain("UX_seo_keywords_org_key")
            .And.Contain("UX_seo_page_keyword_mappings_active_primary").And.Contain("WHERE mapping_type = N'Primary' AND status = N'Active'")
            .And.Contain("UX_seo_page_keyword_mappings_active_page_keyword")
            .And.Contain("FK_seo_page_keyword_mappings_org").And.Contain("FK_seo_page_keyword_mappings_website").And.Contain("FK_seo_page_keyword_mappings_keyword")
            .And.Contain("IX_seo_page_keyword_mappings_website_status").And.Contain("IX_seo_page_keyword_mappings_keyword");
    }

    [Fact]
    public void V039_PreventsDuplicateCandidatesAndJobs_AndValidatesEvidenceJson()
    {
        var sql = Script();

        sql.Should().Contain("UX_seo_keyword_cannibalization_fingerprint")
            .And.Contain("CK_seo_keyword_cannibalization_status").And.Contain("ISJSON(evidence_json) = 1")
            .And.Contain("FK_seo_keyword_cannibalization_job").And.Contain("IX_seo_keyword_cannibalization_job")
            .And.Contain("UX_seo_cannibalization_runs_active_job").And.Contain("WHERE status IN (N'Pending', N'Running')");
    }
}

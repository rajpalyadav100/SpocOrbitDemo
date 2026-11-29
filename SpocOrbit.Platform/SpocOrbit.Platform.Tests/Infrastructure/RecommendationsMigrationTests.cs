using System.Text.RegularExpressions;
using FluentAssertions;
using SpocOrbit.Platform.Infrastructure.PersistentAdapters.SqlServer.Migrations;
using Xunit;

namespace SpocOrbit.Platform.Tests.Infrastructure;

/// <summary>BE-ON-011: static checks on V041 (recommendations, versions, audit, AI usage, settings, AI plan feature) - no SQL Server needed.</summary>
public sealed class RecommendationsMigrationTests
{
    private const string Name = "V041__recommendations.sql";

    private static string Script()
    {
        using var stream = typeof(SqlScriptMigrator).Assembly.GetManifestResourceStream($"SpocOrbit.Platform.Infrastructure.Scripts.SqlServer.{Name}");
        stream.Should().NotBeNull($"{Name} must be embedded so the migrator applies it");
        return new StreamReader(stream!).ReadToEnd();
    }

    [Fact]
    public void V041_IsAdditiveIdempotentAndMigratorCompatible()
    {
        var sql = Script();

        sql.Should().NotContainEquivalentOf("DROP ").And.NotContainEquivalentOf("DELETE ").And.NotContainEquivalentOf("UPDATE ");
        Regex.IsMatch(sql, @"^\s*GO\s*$", RegexOptions.Multiline | RegexOptions.IgnoreCase).Should().BeFalse();
        foreach (var table in new[] { "seo_page_recommendations", "seo_page_recommendation_versions", "seo_page_recommendation_audit", "seo_ai_usage_logs", "seo_recommendation_settings" })
        {
            sql.Should().Contain($"IF OBJECT_ID(N'dbo.{table}', N'U') IS NULL");
        }
        sql.Should().NotContain("ALTER TABLE dbo.fix_recommendations", "the Fix Center table is reused as-is, not extended");
    }

    [Fact]
    public void V041_PreservesHistoryAndEnforcesDeduplicationAndTenantOwnership()
    {
        var sql = Script();

        sql.Should().NotContainEquivalentOf("ON DELETE CASCADE", "versions and audit rows are history and are never cascaded");
        sql.Should().Contain("UX_seo_page_recommendations_fingerprint");              // deterministic rule-recommendation idempotency
        sql.Should().Contain("UX_seo_page_recommendation_versions_number");           // a concurrent writer can never overwrite a version
        sql.Should().Contain("UX_seo_ai_usage_logs_key");                              // retry never charges twice
        sql.Should().Contain("FK_seo_page_recommendations_website").And.Contain("FK_seo_page_recommendations_job").And.Contain("FK_seo_page_recommendations_page");
        foreach (var index in new[] { "IX_seo_page_recommendations_website_status", "IX_seo_page_recommendations_website_priority", "IX_seo_page_recommendations_crawl_job",
                     "IX_seo_page_recommendations_crawl_page", "IX_seo_page_recommendations_type" })
        {
            sql.Should().Contain(index);
        }
        sql.Should().Contain("onpage_ai_credits");
    }

    [Fact]
    public void V097_IsAdditiveIdempotentAndEnforcesOneClaimPerTenantOperationAndKey()
    {
        using var stream = typeof(SqlScriptMigrator).Assembly.GetManifestResourceStream("SpocOrbit.Platform.Infrastructure.Scripts.SqlServer.V097__recommendation_request_idempotency.sql");
        stream.Should().NotBeNull("V097 must be embedded so the migrator applies it");
        var sql = new StreamReader(stream!).ReadToEnd();

        sql.Should().NotContainEquivalentOf("DROP ").And.NotContainEquivalentOf("DELETE ").And.NotContainEquivalentOf("UPDATE ");
        Regex.IsMatch(sql, @"^\s*GO\s*$", RegexOptions.Multiline | RegexOptions.IgnoreCase).Should().BeFalse();
        sql.Should().Contain("IF OBJECT_ID(N'dbo.seo_recommendation_requests', N'U') IS NULL");
        sql.Should().Contain("UX_seo_recommendation_requests_key ON dbo.seo_recommendation_requests (organization_id, operation, idempotency_key)");
    }

    [Fact]
    public void V042_IsGuardedIdempotentAndOnlyWidensTheRecommendationSchema()
    {
        using var stream = typeof(SqlScriptMigrator).Assembly.GetManifestResourceStream("SpocOrbit.Platform.Infrastructure.Scripts.SqlServer.V042__recommendation_contract_alignment.sql");
        stream.Should().NotBeNull("V042 must be embedded so the migrator applies it");
        var sql = new StreamReader(stream!).ReadToEnd();

        Regex.IsMatch(sql, @"^\s*GO\s*$", RegexOptions.Multiline | RegexOptions.IgnoreCase).Should().BeFalse();
        sql.Should().NotContainEquivalentOf("DELETE ").And.NotContainEquivalentOf("UPDATE ").And.NotContainEquivalentOf("DROP TABLE").And.NotContainEquivalentOf("DROP COLUMN");
        sql.Should().Contain("COL_LENGTH(N'dbo.seo_page_recommendations', N'ai_suggestion_json') IS NULL");   // additive columns are guarded
        sql.Should().Contain("COL_LENGTH(N'dbo.seo_recommendation_settings', N'allowed_models_json') IS NULL");
        sql.Should().Contain("definition NOT LIKE N'%TitleMeta%'").And.Contain("definition NOT LIKE N'%RuleAndAi%'");   // each constraint swap runs once
        sql.Should().Contain("N'TitleOptimization'").And.Contain("N'RuleAi'");                                         // legacy values stay valid
    }
}

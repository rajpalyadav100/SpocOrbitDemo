using System.Text.RegularExpressions;
using FluentAssertions;
using SpocOrbit.Platform.Application.Seo;
using SpocOrbit.Platform.Domain.Constants;
using SpocOrbit.Platform.Infrastructure.PersistentAdapters.SqlServer.Migrations;
using Xunit;

namespace SpocOrbit.Platform.Tests.Infrastructure;

/// <summary>GAP-32: static checks on V098 (no SQL Server needed).</summary>
public sealed class Gap32MigrationTests
{
    private const string V098 = "SpocOrbit.Platform.Infrastructure.Scripts.SqlServer.V098__gap32_onpage_limit_values.sql";

    /// <summary>D2: every metered On-Page code, plus max_pages_per_website, must get a row on every plan, or the feature is blocked.</summary>
    private static IEnumerable<string> RequiredCodes =>
        OnPageFeatureCodes.Monthly.Concat(OnPageFeatureCodes.LiveCount).Append(FeatureCodes.MaxPagesPerWebsite);

    [Fact]
    public void V098_IsEmbeddedSeedOnlyAndIdempotent_AndCoversEveryMeteredCodeForEveryPlan()
    {
        using var stream = typeof(SqlScriptMigrator).Assembly.GetManifestResourceStream(V098);
        stream.Should().NotBeNull("V098 must be embedded so the migrator applies it");
        var sql = new StreamReader(stream!).ReadToEnd();

        sql.Should().Contain("MERGE dbo.plan_features WITH (HOLDLOCK)").And.Contain("WHEN NOT MATCHED THEN")
            .And.Contain("WHEN MATCHED AND").And.Contain("p.is_active = 1");
        sql.Should().NotContainEquivalentOf("DROP ").And.NotContainEquivalentOf("ALTER ").And.NotContainEquivalentOf("DELETE ");
        Regex.IsMatch(sql, @"^\s*GO\s*$", RegexOptions.Multiline | RegexOptions.IgnoreCase).Should().BeFalse();

        foreach (var code in RequiredCodes)
            for (var plan = 0; plan <= 3; plan++)
                Regex.IsMatch(sql, $@"\({plan},\s*N'{code}',").Should().BeTrue($"plan {plan} needs a {code} row (D2: missing row = blocked)");
    }
}

/// <summary>
/// GAP-32 done-when, against a real SQL Server (skipped unless SPOCORBIT_TEST_SQLSERVER is set; the fixture migrates to the latest
/// script): every active plan has a plan_features row for every metered On-Page code, with the approved value.
/// </summary>
[Collection(LiveSqlServerCollection.Name)]
public sealed class Gap32LiveSqlTests
{
    private readonly LiveSqlServerFixture _db;

    public Gap32LiveSqlTests(LiveSqlServerFixture db) => _db = db;

    [SqlServerFact]
    public async Task PlanFeatures_AfterMigration_MatchTheApprovedOnPageTable()
    {
        const string sql = """
            SELECT COUNT(*)
            FROM dbo.plans p
            JOIN (VALUES
                (0, N'onpage_pages_per_month', 50, 1), (1, N'onpage_pages_per_month', 3000, 1),
                (2, N'onpage_pages_per_month', 60000, 1), (3, N'onpage_pages_per_month', 1000000, 1),
                (0, N'onpage_keyword_mappings', 25, 1), (1, N'onpage_keyword_mappings', 500, 1),
                (2, N'onpage_keyword_mappings', 2500, 1), (3, N'onpage_keyword_mappings', 10000, 1),
                (0, N'max_pages_per_website', 8, 1), (1, N'max_pages_per_website', 100, 1),
                (2, N'max_pages_per_website', 500, 1), (3, N'max_pages_per_website', 2000, 1),
                (0, N'onpage_ai_credits', 0, 0), (1, N'onpage_ai_credits', 200, 1),
                (2, N'onpage_ai_credits', 1000, 1), (3, N'onpage_ai_credits', 5000, 1),
                (0, N'onpage_performance_pages', 20, 0), (1, N'onpage_performance_pages', 500, 1),
                (2, N'onpage_performance_pages', 2500, 1), (3, N'onpage_performance_pages', 10000, 1),
                (0, N'onpage_reports_per_month', 5, 1), (1, N'onpage_reports_per_month', 50, 1),
                (2, N'onpage_reports_per_month', 250, 1), (3, N'onpage_reports_per_month', 1000, 1),
                (0, N'onpage_report_exports_per_month', 20, 1), (1, N'onpage_report_exports_per_month', 200, 1),
                (2, N'onpage_report_exports_per_month', 1000, 1), (3, N'onpage_report_exports_per_month', 5000, 1),
                (0, N'onpage_cms_changes_per_month', 0, 0), (1, N'onpage_cms_changes_per_month', 50, 1),
                (2, N'onpage_cms_changes_per_month', 500, 1), (3, N'onpage_cms_changes_per_month', 5000, 1)
            ) AS a(plan_code, feature_code, numeric_limit, is_enabled) ON a.plan_code = p.code
            LEFT JOIN dbo.plan_features pf ON pf.plan_id = p.id AND pf.feature_code = a.feature_code
            WHERE p.is_active = 1
              AND (pf.id IS NULL OR pf.numeric_limit IS NULL OR pf.numeric_limit <> a.numeric_limit
                   OR pf.is_enabled <> CAST(a.is_enabled AS BIT));
            """;

        (await _db.ScalarAsync<int>(sql)).Should().Be(0, "every active plan must have the approved row for each On-Page code (GAP-32)");
    }
}

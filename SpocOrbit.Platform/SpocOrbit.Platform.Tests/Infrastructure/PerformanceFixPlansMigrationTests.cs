using System.Text.RegularExpressions;
using FluentAssertions;
using SpocOrbit.Platform.Infrastructure.PersistentAdapters.SqlServer.Migrations;
using Xunit;

namespace SpocOrbit.Platform.Tests.Infrastructure;

/// <summary>DG-ON-012 Flow 2: static checks on V046 (fix plans, items, history, comparisons) - no SQL Server needed.</summary>
public sealed class PerformanceFixPlansMigrationTests
{
    private const string Name = "V046__performance_fix_plans.sql";

    private static string Script()
    {
        using var stream = typeof(SqlScriptMigrator).Assembly.GetManifestResourceStream($"SpocOrbit.Platform.Infrastructure.Scripts.SqlServer.{Name}");
        stream.Should().NotBeNull($"{Name} must be embedded so the migrator applies it");
        return new StreamReader(stream!).ReadToEnd();
    }

    [Fact]
    public void V046_IsAdditiveIdempotentAndKeepsHistory()
    {
        var sql = Script();

        sql.Should().NotContainEquivalentOf("DROP ").And.NotContainEquivalentOf("DELETE ").And.NotContainEquivalentOf("UPDATE ").And.NotContainEquivalentOf("ALTER TABLE");
        sql.Should().NotContainEquivalentOf("ON DELETE CASCADE", "history and comparisons are never cascaded away");
        Regex.IsMatch(sql, @"^\s*GO\s*$", RegexOptions.Multiline | RegexOptions.IgnoreCase).Should().BeFalse();
        foreach (var table in new[] { "seo_performance_fix_plans", "seo_performance_fix_plan_items", "seo_performance_fix_history", "seo_performance_comparisons" })
        {
            sql.Should().Contain($"IF OBJECT_ID(N'dbo.{table}', N'U') IS NULL");
        }
        sql.Should().NotContain("REFERENCES dbo.fix_", "the Fix Center tables are reused as-is, not extended or referenced");
    }

    [Fact]
    public void V046_EnforcesOwnershipAndDeduplication()
    {
        var sql = Script();

        sql.Should().Contain("UX_seo_performance_fix_plan_items_rec");      // a recommendation is on a plan once
        sql.Should().Contain("UX_seo_performance_fix_history_dedupe");      // a repeated re-audit or comparison is recorded once
        sql.Should().Contain("UX_seo_performance_comparisons_key");         // one stored row per audit pair, page, device, type and metric
        Regex.Matches(sql, @"organization_id\s+UNIQUEIDENTIFIER\s+NOT NULL").Count.Should().Be(4, "every Flow 2 table carries the tenant");
    }
}

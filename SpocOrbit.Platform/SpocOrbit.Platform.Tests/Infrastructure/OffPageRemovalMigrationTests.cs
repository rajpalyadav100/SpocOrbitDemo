using System.Text.RegularExpressions;
using FluentAssertions;
using SpocOrbit.Platform.Infrastructure.PersistentAdapters.SqlServer.Migrations;
using Xunit;

namespace SpocOrbit.Platform.Tests.Infrastructure;

/// <summary>OFF-REMOVE-001: static checks on V103 - no SQL Server needed.</summary>
public sealed class OffPageRemovalMigrationTests
{
    private static string LoadV103()
    {
        using var stream = typeof(SqlScriptMigrator).Assembly.GetManifestResourceStream(
            "SpocOrbit.Platform.Infrastructure.Scripts.SqlServer.V103__remove_offpage_seo.sql");
        stream.Should().NotBeNull("V103 must be embedded so the migrator applies it");
        return new StreamReader(stream!).ReadToEnd();
    }

    [Fact]
    public void V103_DropsOnlyOffPageTables_AndTheOffPagePlanFeature()
    {
        // Check the executable SQL only (the header comment names the tables it deliberately leaves alone).
        var sql = Regex.Replace(LoadV103(), @"--[^\r\n]*", string.Empty);

        sql.Should().Contain("N'off[_]page[_]%'", "every Off-Page table carries the off_page_ prefix");
        sql.Should().Contain("N'SEO_DataProviders'").And.Contain("N'SEO_ProviderConnections'");
        sql.Should().Contain("DELETE FROM dbo.plan_features WHERE feature_code = N'offpage_seo'");

        // On-Page and shared schema must never be dropped by this script.
        sql.Should().NotContain("seo[_]").And.NotContain("onpage[_]").And.NotContain("seo_ai_usage_logs").And.NotContainEquivalentOf("DROP COLUMN");
        Regex.Matches(sql, @"DROP TABLE dbo\.(?!' \+ QUOTENAME)", RegexOptions.IgnoreCase).Should().BeEmpty("tables are dropped only through the prefix filter");
    }

    [Fact]
    public void V103_IsIdempotent_AndHasNoGoSeparators()
    {
        var sql = LoadV103();

        sql.Should().Contain("IF LEN(@sql) > 0 EXEC sp_executesql @sql;", "a re-run finds nothing to drop and does nothing");
        sql.Should().Contain("IF OBJECT_ID(N'dbo.plan_features', N'U') IS NOT NULL");
        Regex.IsMatch(sql, @"^\s*GO\s*$", RegexOptions.Multiline | RegexOptions.IgnoreCase).Should().BeFalse();
    }
}

using System.Text.RegularExpressions;
using FluentAssertions;
using SpocOrbit.Platform.Infrastructure.PersistentAdapters.SqlServer.Migrations;
using Xunit;

namespace SpocOrbit.Platform.Tests.Infrastructure;

/// <summary>DG-ON-004: static checks on V031 - no SQL Server needed.</summary>
public sealed class TechnicalSeoMigrationTests
{
    [Fact]
    public void V031_IsEmbeddedAdditiveAndIdempotent_WithVersionedRulesAndValidatedJson()
    {
        using var stream = typeof(SqlScriptMigrator).Assembly.GetManifestResourceStream("SpocOrbit.Platform.Infrastructure.Scripts.SqlServer.V031__technical_seo_rules.sql");
        stream.Should().NotBeNull("V031 must be embedded so the migrator applies it");
        var sql = new StreamReader(stream!).ReadToEnd();

        sql.Should().Contain("UX_seo_technical_rules_code_version").And.Contain("UX_seo_technical_rule_overrides_org_code")
            .And.Contain("seo_technical_evaluations");
        Regex.Matches(sql, @"ISJSON\(").Count.Should().BeGreaterOrEqualTo(3);
        Regex.Matches(sql, @"IF OBJECT_ID\(N'dbo\.seo_technical_\w+', N'U'\) IS NULL").Count.Should().Be(3);
        sql.Should().NotContainEquivalentOf("DROP ").And.NotContainEquivalentOf("ALTER TABLE dbo.seo_findings");
        Regex.IsMatch(sql, @"^\s*GO\s*$", RegexOptions.Multiline | RegexOptions.IgnoreCase).Should().BeFalse();
        sql.Should().NotContain("N'TECH-011'", "TECH-011..015 are not specified yet and must not be invented");
    }
}

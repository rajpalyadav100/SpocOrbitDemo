using System.Text.RegularExpressions;
using FluentAssertions;
using SpocOrbit.Platform.Infrastructure.PersistentAdapters.SqlServer.Migrations;
using Xunit;

namespace SpocOrbit.Platform.Tests.Infrastructure;

/// <summary>GAP-08: static checks on V094 - no SQL Server needed.</summary>
public sealed class Gap08MigrationTests
{
    [Fact]
    public void V094_IsEmbeddedAdditiveAndIdempotent_AndSeedsTech011To013()
    {
        using var stream = typeof(SqlScriptMigrator).Assembly.GetManifestResourceStream(
            "SpocOrbit.Platform.Infrastructure.Scripts.SqlServer.V094__gap08_technical_hreflang_https.sql");
        stream.Should().NotBeNull("V094 must be embedded so the migrator applies it");
        var sql = new StreamReader(stream!).ReadToEnd();

        sql.Should().Contain("IF COL_LENGTH(N'dbo.SEO_PageFacts', N'insecure_resources_json') IS NULL").And.Contain("ISJSON(insecure_resources_json)");
        sql.Should().Contain("N'TECH-011'").And.Contain("N'TECH-012'").And.Contain("N'TECH-013'").And.Contain("WHEN NOT MATCHED THEN");
        sql.Should().NotContainEquivalentOf("DROP ").And.NotContainEquivalentOf("WHEN MATCHED THEN");
        Regex.IsMatch(sql, @"^\s*GO\s*$", RegexOptions.Multiline | RegexOptions.IgnoreCase).Should().BeFalse();
    }
}

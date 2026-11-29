using System.Text.RegularExpressions;
using FluentAssertions;
using SpocOrbit.Platform.Infrastructure.PersistentAdapters.SqlServer.Migrations;
using Xunit;

namespace SpocOrbit.Platform.Tests.Infrastructure;

/// <summary>GAP-35: static checks on V100 - no SQL Server needed.</summary>
public sealed class Gap35MigrationTests
{
    [Fact]
    public void V100_IsEmbeddedAndIdempotent_AndSeedsTech014WithDefaultMaxDepth()
    {
        using var stream = typeof(SqlScriptMigrator).Assembly.GetManifestResourceStream(
            "SpocOrbit.Platform.Infrastructure.Scripts.SqlServer.V100__gap35_technical_click_depth.sql");
        stream.Should().NotBeNull("V100 must be embedded so the migrator applies it");
        var sql = new StreamReader(stream!).ReadToEnd();

        sql.Should().Contain("N'TECH-014'").And.Contain("N'{\"maxDepth\":3}'").And.Contain("WHEN NOT MATCHED THEN");
        sql.Should().NotContainEquivalentOf("DROP ").And.NotContainEquivalentOf("WHEN MATCHED THEN").And.NotContainEquivalentOf("ALTER TABLE");
        Regex.IsMatch(sql, @"^\s*GO\s*$", RegexOptions.Multiline | RegexOptions.IgnoreCase).Should().BeFalse();
    }
}

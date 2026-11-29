using FluentAssertions;
using SpocOrbit.Platform.Infrastructure.PersistentAdapters.SqlServer.Migrations;
using Xunit;

namespace SpocOrbit.Platform.Tests.Infrastructure;

/// <summary>Design gap 7: static checks on V101 (no SQL Server needed).</summary>
public sealed class DesignGap7MigrationTests
{
    private const string V101 = "SpocOrbit.Platform.Infrastructure.Scripts.SqlServer.V101__sitemap_sources.sql";

    [Fact]
    public void V101_IsEmbedded_Additive_AndIdempotent()
    {
        using var stream = typeof(SqlScriptMigrator).Assembly.GetManifestResourceStream(V101);
        stream.Should().NotBeNull("V101 must be embedded so the migrator applies it");
        var sql = new StreamReader(stream!).ReadToEnd();

        sql.Should().Contain("IF OBJECT_ID(N'dbo.seo_sitemap_sources', N'U') IS NULL");
        sql.Should().Contain("IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_seo_sitemap_sources_audit'");
        sql.Should().Contain("ON DELETE CASCADE");
        sql.Should().NotContainAny("DROP ", "ALTER TABLE dbo.seo_sitemap_audits");
    }
}

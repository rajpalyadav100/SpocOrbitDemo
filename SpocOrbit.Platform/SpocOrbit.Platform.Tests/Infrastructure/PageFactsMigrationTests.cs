using System.Text.RegularExpressions;
using SpocOrbit.Platform.Infrastructure.PersistentAdapters.SqlServer.Migrations;
using FluentAssertions;
using Xunit;

namespace SpocOrbit.Platform.Tests.Infrastructure;

/// <summary>DG-ON-003: static checks on V028 (table) and V029 (claim lease) - no SQL Server needed.</summary>
public sealed class PageFactsMigrationTests
{
    private static string Script(string name)
    {
        using var stream = typeof(SqlScriptMigrator).Assembly.GetManifestResourceStream($"SpocOrbit.Platform.Infrastructure.Scripts.SqlServer.{name}");
        stream.Should().NotBeNull($"{name} must be embedded so the migrator applies it");
        return new StreamReader(stream!).ReadToEnd();
    }

    [Fact]
    public void V028_DefinesTheKeysConstraintsAndIndexes_AndStoresNoRawHtml()
    {
        var sql = Script("V028__SEO_PageFacts_SQL_Server.sql");

        sql.Should().Contain("UQ_SEO_PageFacts_crawl_page_id").And.Contain("FK_SEO_PageFacts_crawl_pages")
            .And.Contain("CK_SEO_PageFacts_extraction_status").And.Contain("CK_SEO_PageFacts_word_count")
            .And.Contain("IX_SEO_PageFacts_extraction_status").And.Contain("IX_SEO_PageFacts_content_hash");
        Regex.Matches(sql, @"ISJSON\(").Count.Should().BeGreaterOrEqualTo(8);
        sql.Should().NotContainEquivalentOf("raw_html").And.NotContainEquivalentOf("html_content");
    }

    [Fact]
    public void V029_IsAdditiveAndIdempotent_AndCompatibleWithTheMigratorSplitter()
    {
        var sql = Script("V029__page_facts_claim_lease.sql");

        sql.Should().Contain("IF COL_LENGTH(N'dbo.SEO_PageFacts', N'claimed_at') IS NULL");
        sql.Should().NotContainEquivalentOf("DROP ").And.NotContainEquivalentOf("UPDATE ");
        Regex.IsMatch(sql, @"^\s*GO\s*$", RegexOptions.Multiline | RegexOptions.IgnoreCase).Should().BeFalse();
    }
}

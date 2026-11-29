using System.Text.RegularExpressions;
using FluentAssertions;
using SpocOrbit.Platform.Infrastructure.PersistentAdapters.SqlServer.Migrations;
using Xunit;

namespace SpocOrbit.Platform.Tests.Infrastructure;

/// <summary>DG-ON-005: static checks on V033 - no SQL Server needed.</summary>
public sealed class MetadataAnalysisMigrationTests
{
    [Fact]
    public void V033_IsEmbeddedAdditiveAndIdempotent_WithOneActiveRunPerAudit()
    {
        using var stream = typeof(SqlScriptMigrator).Assembly.GetManifestResourceStream("SpocOrbit.Platform.Infrastructure.Scripts.SqlServer.V033__metadata_analysis_evaluations.sql");
        stream.Should().NotBeNull("V033 must be embedded so the migrator applies it");
        var sql = new StreamReader(stream!).ReadToEnd();

        sql.Should().Contain("IF OBJECT_ID(N'dbo.seo_metadata_evaluations', N'U') IS NULL")
            .And.Contain("UX_seo_metadata_evaluations_active_job").And.Contain("ISJSON(results_json)");
        Regex.IsMatch(sql, @"UX_seo_metadata_evaluations_active_job[^;]*WHERE status IN \(N'Pending', N'Running'\)", RegexOptions.Singleline).Should().BeTrue();
        sql.Should().NotContainEquivalentOf("DROP ").And.NotContainEquivalentOf("ALTER TABLE dbo.seo_findings")
            .And.NotContainEquivalentOf("CREATE TABLE dbo.seo_page_metadata").And.NotContainEquivalentOf("BEGIN TRANSACTION");
        Regex.IsMatch(sql, @"^\s*GO\s*$", RegexOptions.Multiline | RegexOptions.IgnoreCase).Should().BeFalse();
    }
}

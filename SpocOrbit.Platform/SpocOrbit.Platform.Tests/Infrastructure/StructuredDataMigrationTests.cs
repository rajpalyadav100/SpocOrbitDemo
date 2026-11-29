using System.Text.RegularExpressions;
using FluentAssertions;
using SpocOrbit.Platform.Infrastructure.PersistentAdapters.SqlServer.Migrations;
using Xunit;

namespace SpocOrbit.Platform.Tests.Infrastructure;

/// <summary>BE-ON-009: static checks on V038 (additive, idempotent, tenant-scoped, duplicate prevention, indexes, historical retention) - no SQL Server needed.</summary>
public sealed class StructuredDataMigrationTests
{
    private static string Script()
    {
        using var stream = typeof(SqlScriptMigrator).Assembly.GetManifestResourceStream("SpocOrbit.Platform.Infrastructure.Scripts.SqlServer.V038__structured_data.sql");
        stream.Should().NotBeNull("V038 must be embedded so the migrator applies it");
        return new StreamReader(stream!).ReadToEnd();
    }

    [Fact]
    public void V038_IsAdditiveIdempotentAndMigratorCompatible_AndNeverCascadesHistoricalData()
    {
        var sql = Script();

        sql.Should().NotContainEquivalentOf("DROP ").And.NotContainEquivalentOf("DELETE ").And.NotContainEquivalentOf("UPDATE ").And.NotContainEquivalentOf("CASCADE");
        Regex.IsMatch(sql, @"^\s*GO\s*$", RegexOptions.Multiline | RegexOptions.IgnoreCase).Should().BeFalse();
        sql.Should().Contain("IF OBJECT_ID(N'dbo.SEO_StructuredData', N'U') IS NULL").And.Contain("IF OBJECT_ID(N'dbo.seo_structured_data_runs', N'U') IS NULL")
            .And.Contain("IF NOT EXISTS (SELECT 1 FROM sys.indexes");
    }

    [Fact]
    public void V038_LinksEntitiesToTenantWebsiteAuditAndPage_PreventsDuplicates_AndIndexesTheFilters()
    {
        var sql = Script();

        sql.Should().Contain("FK_SEO_StructuredData_org").And.Contain("FK_SEO_StructuredData_website").And.Contain("FK_SEO_StructuredData_job").And.Contain("FK_SEO_StructuredData_page")
            .And.Contain("UX_SEO_StructuredData_page_entity").And.Contain("(crawl_page_id, entity_key)")
            .And.Contain("UX_seo_structured_data_runs_active_job").And.Contain("WHERE status IN (N'Pending', N'Running')")
            .And.Contain("validation_source").And.Contain("validator_version")
            .And.Contain("parsing_status").And.Contain("validation_status").And.Contain("rich_result_status")
            .And.Contain("IX_SEO_StructuredData_job_validation").And.Contain("IX_SEO_StructuredData_job_type").And.Contain("IX_SEO_StructuredData_page")
            .And.Contain("ISJSON(validation_errors) = 1");
    }
}

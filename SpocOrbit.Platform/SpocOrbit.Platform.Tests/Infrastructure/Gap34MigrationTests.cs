using FluentAssertions;
using SpocOrbit.Platform.Application.Ports.Out;
using SpocOrbit.Platform.Infrastructure.PersistentAdapters.SqlServer.Migrations;
using Xunit;

namespace SpocOrbit.Platform.Tests.Infrastructure;

/// <summary>GAP-34: static checks on V099 (no SQL Server needed).</summary>
public sealed class Gap34MigrationTests
{
    private const string V099 = "SpocOrbit.Platform.Infrastructure.Scripts.SqlServer.V099__gap34_issue_run_status_content.sql";

    [Fact]
    public void V099_IsEmbedded_AndTheModuleConstraintAllowsEveryAuditIssueModule()
    {
        using var stream = typeof(SqlScriptMigrator).Assembly.GetManifestResourceStream(V099);
        stream.Should().NotBeNull("V099 must be embedded so the migrator applies it");
        var sql = new StreamReader(stream!).ReadToEnd();

        // Idempotent: the constraint is dropped only while it lacks ContentAnalysis, and added only when missing.
        sql.Should().Contain("NOT LIKE N'%ContentAnalysis%'").And.Contain("AND NOT EXISTS");

        // Every module a service writes to seo_audit_issue_run_status must pass the CHECK, or the overlay upsert fails.
        foreach (var module in new[] { AuditIssueModules.LinksImages, AuditIssueModules.StructuredData, AuditIssueModules.Metadata,
                     AuditIssueModules.TechnicalSeo, AuditIssueModules.Sitemaps, AuditIssueModules.ContentAnalysis })
            sql.Should().Contain($"N'{module}'");
    }
}

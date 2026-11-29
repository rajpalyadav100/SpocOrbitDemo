using System.Text.RegularExpressions;
using FluentAssertions;
using SpocOrbit.Platform.Infrastructure.PersistentAdapters.SqlServer.Migrations;
using Xunit;

namespace SpocOrbit.Platform.Tests.Infrastructure;

/// <summary>BE-ON-015: static checks on V051 (CMS connections, change applications, audit, plan features): additive, idempotent, no secret columns - no SQL Server needed.</summary>
public sealed class CmsMigrationTests
{
    private const string Name = "V051__cms_integration.sql";

    private static string Script()
    {
        using var stream = typeof(SqlScriptMigrator).Assembly.GetManifestResourceStream($"SpocOrbit.Platform.Infrastructure.Scripts.SqlServer.{Name}");
        stream.Should().NotBeNull($"{Name} must be embedded so the migrator applies it");
        return new StreamReader(stream!).ReadToEnd();
    }

    [Fact]
    public void V051_IsAdditiveIdempotentAndMigratorCompatible()
    {
        var sql = Script();

        sql.Should().NotContainEquivalentOf("DROP ").And.NotContainEquivalentOf("DELETE ").And.NotContainEquivalentOf("UPDATE ");
        Regex.IsMatch(sql, @"^\s*GO\s*$", RegexOptions.Multiline | RegexOptions.IgnoreCase).Should().BeFalse();
        foreach (var table in new[] { "cms_connections", "cms_change_applications", "cms_audit_events" })
        {
            sql.Should().Contain($"IF OBJECT_ID(N'dbo.{table}', N'U') IS NULL");
        }
        sql.Should().Contain("MERGE dbo.plan_features WITH (HOLDLOCK)").And.Contain("WHEN NOT MATCHED THEN");
        sql.Should().Contain("onpage_cms_integration").And.Contain("onpage_cms_changes_per_month");
    }

    [Fact]
    public void V051_StoresNoSecretsAndGuardsAgainstDuplicatePublishing()
    {
        var sql = Script();

        sql.Should().Contain("credential_ref");
        Regex.IsMatch(sql, @"^\s+\w*(password|secret|token|api_key|access_key)\w*\s+(N?VARCHAR|N?CHAR|VARBINARY)", RegexOptions.Multiline | RegexOptions.IgnoreCase)
            .Should().BeFalse("CMS secrets must live only in the secret store");
        sql.Should().Contain("CREATE UNIQUE INDEX ux_cms_change_open").And.Contain("N'Queued', N'Processing'");
        sql.Should().Contain("REFERENCES dbo.seo_page_recommendations (id)").And.Contain("REFERENCES dbo.websites (id)").And.Contain("REFERENCES dbo.organizations (id)");
    }
}

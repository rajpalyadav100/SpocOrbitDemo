using System.Text.RegularExpressions;
using SpocOrbit.Platform.Infrastructure.PersistentAdapters.SqlServer.Migrations;
using FluentAssertions;
using Xunit;

namespace SpocOrbit.Platform.Tests.Infrastructure;

/// <summary>
/// GAP-02: static checks on the embedded T-SQL migration scripts (no database). They check rules, not a fixed list:
/// names are well-formed and unique, the runner's ordinal order holds, only the known version duplicates exist, every
/// <c>GO</c> line is a plain separator the runner splits on, and no PostgreSQL syntax is present.
/// GAP-12: the known duplicates are pinned by exact file name, so any further script that reuses a version fails.
/// GAP-28: the V093 pair is pinned (not renumbered) and checked to reference no common table.
/// A clean-database run is covered by <see cref="SqlServerMigrationsLiveSqlTests"/>.
/// </summary>
public sealed class SqlServerMigrationScriptsTests
{
    private const string ScriptPrefix = "SpocOrbit.Platform.Infrastructure.Scripts.SqlServer.";

    /// <summary>
    /// GAP-12 (decision D1): the only scripts allowed to share a version number. They are already applied and recorded in
    /// <c>schema_migrations</c> by full file name, so they must never be renamed or renumbered. This list is closed:
    /// a new script takes the highest version + 1, and adding to this list needs an explicit team decision.
    /// </summary>
    private static readonly string[] KnownDuplicateScripts =
    [
        "V035__Links_Images_Schema_SQL_Server.sql",
        "V035__content_analysis.sql",
        "V036__Sitemap_Analysis_SQL_Server_Schema.sql",
        "V036__links_images_analysis.sql",
        "V065__Backlink_Opportunity_Discovery_Database_Schema.sql",
        "V065__strategy_runner_and_decisions.sql",
        "V076__AI_SEO_Growth_Manager_and_Autonomous_Workflows_Database_Schema.sql",
        "V076__roi_reconcile.sql",
        // GAP-27/GAP-28: GAP-09 and GAP-18 both shipped V093 (applied by full name, so neither may be renumbered).
        // Their order is only by file name, so they must not touch the same tables (see V093 test below).
        "V093__gap09_normalize_legacy_schedules.sql",
        "V093__unified_issue_status.sql",
    ];

    /// <summary>Mirror of the separator regex in <see cref="SqlScriptMigrator"/>.</summary>
    private static readonly Regex RunnerGoSeparator = new(
        @"^[ \t]*GO[ \t]*(?:--[^\r\n]*)?\r?$",
        RegexOptions.Multiline | RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    private static IReadOnlyList<(string Name, string Sql)> LoadEmbeddedScripts()
    {
        var assembly = typeof(SqlScriptMigrator).Assembly;
        return assembly.GetManifestResourceNames()
            .Where(n => n.StartsWith(ScriptPrefix, StringComparison.Ordinal) && n.EndsWith(".sql", StringComparison.Ordinal))
            .OrderBy(n => n, StringComparer.Ordinal)
            .Select(n =>
            {
                using var reader = new StreamReader(assembly.GetManifestResourceStream(n)!);
                return (n.Replace(ScriptPrefix, string.Empty), reader.ReadToEnd());
            })
            .ToList();
    }

    [Fact]
    public void EmbeddedScripts_HaveUniqueWellFormedNames_InOrdinalVersionOrder()
    {
        var names = LoadEmbeddedScripts().Select(s => s.Name).ToList();

        names.Should().NotBeEmpty();
        names.Should().OnlyContain(n => Regex.IsMatch(n, @"^V\d{3}__[A-Za-z0-9_]+\.sql$"), "the runner records the full name");
        names.Should().OnlyHaveUniqueItems(n => n.ToUpperInvariant(), "schema_migrations.script_name compares case-insensitively");
        names.Should().Equal(names.OrderBy(n => n, StringComparer.Ordinal), "the runner applies scripts in ordinal name order");
        names.Select(n => int.Parse(n.AsSpan(1, 3))).Should().BeInAscendingOrder();

        typeof(SqlScriptMigrator).Assembly.GetManifestResourceNames()
            .Where(n => n.EndsWith(".sql", StringComparison.Ordinal))
            .Should().OnlyContain(n => n.StartsWith(ScriptPrefix, StringComparison.Ordinal),
                "the PostgreSQL scripts are reference only and must not be embedded");
    }

    /// <summary>
    /// GAP-12: fails when any script other than the pinned known duplicates shares a version number.
    /// GAP-28 rule: a new script takes the highest existing version + 1 (check <c>Scripts/SqlServer</c> before naming it).
    /// Never rename or renumber a script that may be applied anywhere; adding to <see cref="KnownDuplicateScripts"/>
    /// needs an explicit team decision and proof that the duplicates do not depend on each other's order.
    /// </summary>
    [Fact]
    public void EmbeddedScripts_ShareAVersionOnlyForTheKnownDuplicateScripts_AndKeepTheirDependencyOrder()
    {
        var names = LoadEmbeddedScripts().Select(s => s.Name).ToList();

        // Every script whose version is used more than once. Comparing full names (not just version keys) also catches a
        // third script on an already-duplicated version (e.g. another V065) and a rename of a pinned script.
        names.GroupBy(n => n[..4]).Where(g => g.Count() > 1).SelectMany(g => g)
            .Should().BeEquivalentTo(KnownDuplicateScripts, "a new script must take the highest version + 1 (GAP-12 D1)");

        // V036__links_images_analysis extends the tables created by V035__Links_Images_Schema.
        names.IndexOf("V035__Links_Images_Schema_SQL_Server.sql")
            .Should().BeLessThan(names.IndexOf("V036__links_images_analysis.sql")).And.BeGreaterThanOrEqualTo(0);
    }

    /// <summary>
    /// GAP-28: the two V093 scripts run in file-name order only, so that order must not matter. They must not reference
    /// (read or write) any common <c>dbo</c> table. Comments are ignored.
    /// </summary>
    [Fact]
    public void V093Scripts_ReferenceNoCommonTable_SoTheirOrderDoesNotMatter()
    {
        var scripts = LoadEmbeddedScripts();
        var comment = new Regex(@"/\*.*?\*/|--[^\r\n]*", RegexOptions.Singleline | RegexOptions.CultureInvariant);
        var dboTable = new Regex(@"\bdbo\.(\w+)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        HashSet<string> TablesOf(string name) =>
            dboTable.Matches(comment.Replace(scripts.Single(s => s.Name == name).Sql, " "))
                .Select(m => m.Groups[1].Value)
                .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var schedules = TablesOf("V093__gap09_normalize_legacy_schedules.sql");
        var issueStatus = TablesOf("V093__unified_issue_status.sql");

        schedules.Should().NotBeEmpty();
        issueStatus.Should().NotBeEmpty();
        schedules.Intersect(issueStatus, StringComparer.OrdinalIgnoreCase)
            .Should().BeEmpty("the V093 duplicates are pinned only because they are independent of each other (GAP-28)");
    }

    /// <summary>BE-ON-REMOVE-001: V023 drops only On-Page objects (onpage_* tables, onpage_* plan features, the V026/V030 crawl_pages columns).</summary>
    [Fact]
    public void RemoveOnPageScript_DropsOnlyOnPageObjects_AndLeavesAppliedScriptsAlone()
    {
        var sql = LoadEmbeddedScripts().Single(s => s.Name == "V023__remove_onpage_seo.sql").Sql;

        sql.Should().Contain("DROP TABLE dbo.").And.Contain("onpage[_]%");
        sql.Should().Contain("DELETE FROM dbo.plan_features WHERE feature_code LIKE N'onpage[_]%'");
        sql.Should().Contain("N'url_hash'").And.Contain("N'in_sitemap'");
        sql.Should().NotContainEquivalentOf("DROP TABLE dbo.crawl_").And.NotContainEquivalentOf("schema_migrations");
    }

    [Fact]
    public void EmbeddedScripts_ContainNoPostgresSyntax_AndOnlyPlainGoSeparators()
    {
        var forbidden = new Regex(
            @"\bTIMESTAMPTZ\b|\bgen_random_uuid\(|\bnow\(\)|\bON\s+CONFLICT\b|\bIF\s+NOT\s+EXISTS\s+\(?\s*\w+\s*\(|::|\bILIKE\b|\bRETURNING\b|\bBOOLEAN\b|\bUUID\b",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        var stringLiteral = new Regex(@"N?'(?:[^']|'')*'", RegexOptions.CultureInvariant);
        var goLikeLine = new Regex(@"^[ \t]*GO\b[^\n]*", RegexOptions.Multiline | RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        foreach (var (name, sql) in LoadEmbeddedScripts())
        {
            // Literals are data (e.g. V062's N'boolean' check value), not syntax.
            forbidden.IsMatch(stringLiteral.Replace(sql, "''")).Should().BeFalse($"{name} must be T-SQL, not PostgreSQL");

            foreach (Match line in goLikeLine.Matches(sql))
            {
                RunnerGoSeparator.IsMatch(line.Value).Should().BeTrue(
                    $"{name} line '{line.Value.Trim()}' must be a plain GO separator (no repeat count) so the migrator splits on it");
            }

            RunnerGoSeparator.Split(sql).Should().Contain(b => !string.IsNullOrWhiteSpace(b), $"{name} must contain at least one batch");
        }
    }
}

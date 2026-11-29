using FluentAssertions;
using SpocOrbit.Platform.Application.AuditHistory;
using SpocOrbit.Platform.Application.Models.AuditHistory;
using Xunit;

namespace SpocOrbit.Platform.Tests.Application;

/// <summary>DG-ON-013 F1.4: fingerprint-based snapshot comparison with rule-set version disclosure.</summary>
public sealed class SnapshotComparerTests
{
    private static SnapshotRow Snapshot(string ruleSet, int issues) => new()
    {
        Id = Guid.NewGuid(), WebsiteId = Guid.NewGuid(), RuleSetVersion = ruleSet, TotalIssues = issues
    };

    private static SnapshotIssueRow Issue(string fp) => new() { Fingerprint = fp, FindingId = Guid.NewGuid(), RuleCode = "R-" + fp, Severity = 1 };

    private static AuditComparisonResult Compare(SnapshotRow from, SnapshotRow to, SnapshotIssueRow[] a, SnapshotIssueRow[] b, params string[] previouslySeen) =>
        SnapshotComparer.Compare(from, to, a, b, new HashSet<string>(previouslySeen), Array.Empty<SnapshotPageRow>(), Array.Empty<SnapshotPageRow>());

    [Fact]
    public void Compare_ClassifiesByFingerprint()
    {
        var result = Compare(Snapshot("1.0.0", 2), Snapshot("1.0.0", 3),
            new[] { Issue("A"), Issue("B") }, new[] { Issue("B"), Issue("C"), Issue("D") }, previouslySeen: "D");

        string Class(string fp) => result.Issues.Single(i => i.Fingerprint == fp).Classification;
        Class("A").Should().Be("Resolved");
        Class("B").Should().Be("Persistent");
        Class("C").Should().Be("New");
        Class("D").Should().Be("Regressed", "it was seen before the older audit, absent there and is back now");
        result.Totals.Should().Be(new ComparisonTotals(2, 3, 1, 1, 1, 1));
        result.DataState.Should().Be("Available");
    }

    [Fact]
    public void Compare_DifferentRuleSetVersions_AreDisclosed()
    {
        var differing = Compare(Snapshot("1.0.0", 1), Snapshot("1.1.0", 1), new[] { Issue("A") }, new[] { Issue("A") });
        differing.RuleSetVersionsDiffer.Should().BeTrue();
        differing.Warning.Should().Contain("1.0.0").And.Contain("1.1.0");

        var same = Compare(Snapshot("1.0.0", 1), Snapshot("1.0.0", 1), new[] { Issue("A") }, new[] { Issue("A") });
        same.RuleSetVersionsDiffer.Should().BeFalse();
        same.Warning.Should().BeNull();
    }

    [Fact]
    public void Compare_AcrossRuleSetChange_SupersededCodesMatchTheirOwner_AndStayPersistent()
    {
        // GAP-05: before the change one missing title was stored as SEO_TITLE_MISSING and TECH-001; after it, once as META-001.
        static SnapshotIssueRow On(string fp, string code) =>
            new() { Fingerprint = fp, FindingId = Guid.NewGuid(), RuleCode = code, PageUrl = "https://example.com/a", Severity = 2 };

        var result = Compare(Snapshot("1.0.0", 2), Snapshot("1.1.0", 1),
            new[] { On("old-seo", "SEO_TITLE_MISSING"), On("old-tech", "TECH-001") }, new[] { On("new-meta", "META-001") });

        result.RuleSetVersionsDiffer.Should().BeTrue();
        var issue = result.Issues.Should().ContainSingle().Subject;
        (issue.Fingerprint, issue.Classification, issue.OwnerRuleCode).Should().Be(("new-meta", "Persistent", "META-001"));
    }

    [Fact]
    public void Compare_MissingHistoricalIssueRows_IsMarkedPartial()
    {
        var result = Compare(Snapshot("1.0.0", 5), Snapshot("1.0.0", 1), Array.Empty<SnapshotIssueRow>(), new[] { Issue("A") });

        result.DataState.Should().Be("Partial");
        result.Warning.Should().NotBeNull();
    }
}

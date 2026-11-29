using FluentAssertions;
using SpocOrbit.Platform.Application.AuditHistory;
using SpocOrbit.Platform.Application.Models.AuditHistory;
using Xunit;

namespace SpocOrbit.Platform.Tests.Application;

/// <summary>DG-ON-013 F1.5/F1.6: deterministic lifecycle classification that never touches the user's review status.</summary>
public sealed class IssueLifecycleEngineTests
{
    private static readonly Guid Site = Guid.NewGuid();
    private static readonly Guid Job = Guid.NewGuid();
    private static readonly DateTimeOffset Now = new(2026, 11, 10, 0, 0, 0, TimeSpan.Zero);

    private static LifecyclePresentIssue Present(string fp, int findingStatus = 0) => new(fp, Guid.NewGuid(), "RULE", "https://example.com/a", findingStatus);

    private static LifecycleStateRow State(string fp, string classification, string review = "None") => new()
    {
        WebsiteId = Site, Fingerprint = fp, FindingId = Guid.NewGuid(), RuleCode = "RULE", Classification = classification,
        ReviewStatus = review, FirstDetectedAt = Now.AddDays(-5), LastDetectedAt = Now.AddDays(-1)
    };

    private static IReadOnlyList<LifecycleTransition> Run(IReadOnlyList<LifecyclePresentIssue> present, params LifecycleStateRow[] existing) =>
        IssueLifecycleEngine.Evaluate(present, existing.ToDictionary(s => s.Fingerprint), Array.Empty<LifecycleStateRow>(), Site, Job, Now);

    [Fact]
    public void Evaluate_UnseenFingerprint_IsNewAndOpen()
    {
        var result = Run(new[] { Present("fp1") });

        var t = result.Should().ContainSingle().Subject;
        t.State.Classification.Should().Be("New");
        t.State.ReviewStatus.Should().Be("Open", "GAP-18: Open replaces the legacy None");
        t.State.FirstDetectedAt.Should().Be(Now);
        t.PreviousClassification.Should().BeNull();
    }

    [Fact]
    public void Evaluate_UnseenFingerprintIgnoredInATab_StartsIgnored()
    {
        Run(new[] { Present("fp1", findingStatus: 2) }).Should().ContainSingle().Which.State.ReviewStatus.Should().Be("Ignored");
    }

    [Fact]
    public void Evaluate_ResolvedIssueReappears_IsRegressedAndKeepsReviewDecision()
    {
        var result = Run(new[] { Present("fp1") }, State("fp1", "Resolved", review: "Accepted"));

        var t = result.Should().ContainSingle().Subject;
        t.State.Classification.Should().Be("Regressed");
        t.State.ReappearedAt.Should().Be(Now);
        t.State.ReviewStatus.Should().Be("Accepted");
        t.PreviousClassification.Should().Be("Resolved");
    }

    [Fact]
    public void Evaluate_IssueSeenAgain_BecomesPersistentOnce()
    {
        Run(new[] { Present("fp1") }, State("fp1", "New", review: "InReview")).Should().ContainSingle()
            .Which.State.Should().Match<LifecycleStateRow>(s => s.Classification == "Persistent" && s.ReviewStatus == "InReview");

        Run(new[] { Present("fp1") }, State("fp1", "Persistent")).Should().BeEmpty("Persistent staying Persistent is not a transition");
    }

    [Fact]
    public void Evaluate_ResolvableIssueMissingFromAudit_IsResolved()
    {
        var result = IssueLifecycleEngine.Evaluate(Array.Empty<LifecyclePresentIssue>(), new Dictionary<string, LifecycleStateRow>(),
            new[] { State("fp1", "Persistent", review: "Ignored") }, Site, Job, Now);

        var t = result.Should().ContainSingle().Subject;
        t.State.Classification.Should().Be("Resolved");
        t.State.ResolvedAt.Should().Be(Now);
        t.State.ReviewStatus.Should().Be("Ignored");
    }
}

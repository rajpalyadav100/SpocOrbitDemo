using FluentAssertions;
using SpocOrbit.Platform.Application.Configuration;
using SpocOrbit.Platform.Application.Models.Billing;
using SpocOrbit.Platform.Application.Models.Crawl;
using SpocOrbit.Platform.Application.Models.Seo;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Application.Ports.Out;
using SpocOrbit.Platform.Application.Services;
using SpocOrbit.Platform.Domain.Constants;
using SpocOrbit.Platform.Domain.Enum;
using SpocOrbit.Platform.Domain.Exceptions;
using SpocOrbit.Platform.Tests.TestSupport;
using Xunit;

namespace SpocOrbit.Platform.Tests.Application;

/// <summary>
/// PLAN-FREE-001: the SEO copy assistant calls a paid AI provider, so a plan without the AI feature gets a 402 before any page is
/// fetched or any AI request is made (the other collaborators are never touched, so they are not needed here).
/// GAP-03: copy suggestions are metered against the monthly onpage_ai_credits quota.
/// </summary>
public sealed class SeoCopySuggestionPlanTests
{
    private static readonly Guid Org = Guid.NewGuid();
    private static readonly Guid Site = Guid.NewGuid();
    private static readonly Guid Finding = Guid.NewGuid();

    [Fact]
    public async Task GenerateCopySuggestion_PlanWithoutAi_ThrowsEntitlementBeforeCallingTheProvider()
    {
        var entitlements = new FakeEntitlements(enabled: false);
        var svc = new SeoService(null!, null!, null!, null!, null!, new SeoAiOptions { Enabled = true }, entitlements, null!);

        var act = () => svc.GenerateCopySuggestionAsync(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());

        (await act.Should().ThrowAsync<EntitlementException>()).Which.FeatureCode.Should().Be(FeatureCodes.OnPageAiCredits);
        entitlements.Calls.Should().Be(1);
    }

    [Fact]
    public async Task GenerateCopySuggestion_AiCreditsUsedUp_Throws402BeforeCallingTheProvider_AndChargesNothing()
    {
        var credits = new CreditEntitlements(limit: 200, used: 195);
        var assistant = new FakeAssistant(Suggestion());
        var svc = Build(credits, assistant);

        var act = () => svc.GenerateCopySuggestionAsync(Org, Site, Finding);

        var ex = (await act.Should().ThrowAsync<EntitlementException>()).Which;
        ex.FeatureCode.Should().Be(FeatureCodes.OnPageAiCredits);
        ex.Limit.Should().Be(200);
        ex.Used.Should().Be(195);
        assistant.Calls.Should().Be(0);
        credits.Recorded.Should().BeEmpty();
    }

    [Fact]
    public async Task GenerateCopySuggestion_ProviderReturnsSuggestion_ChargesAiCredits()
    {
        var credits = new CreditEntitlements(limit: 200, used: 0);
        var svc = Build(credits, new FakeAssistant(Suggestion()));

        await svc.GenerateCopySuggestionAsync(Org, Site, Finding);

        credits.Recorded.Should().ContainSingle().Which.Should().Be(10);
    }

    [Fact]
    public async Task GenerateCopySuggestion_ProviderFails_ChargesNothing()
    {
        var credits = new CreditEntitlements(limit: 200, used: 0);
        var svc = Build(credits, new FakeAssistant(null));

        await svc.Invoking(s => s.GenerateCopySuggestionAsync(Org, Site, Finding)).Should().ThrowAsync<ExternalServiceException>();

        credits.Recorded.Should().BeEmpty();
    }

    private static SeoCopySuggestionDto Suggestion() => new("New title", "New description", "Grounded in the page.");

    private static SeoService Build(CreditEntitlements credits, FakeAssistant assistant) =>
        new(new FakeFindings(), new FakeWebsiteRepo(Org, Site), null!, new FakeResolver(), assistant,
            new SeoAiOptions { Enabled = true }, credits, new FakeIssueStatusService(new(), (_, _) => 0)); // GAP-27: GAP-18 issue-status port

    /// <summary>AI enabled with a monthly credit quota; records charged deltas.</summary>
    private sealed class CreditEntitlements : IEntitlementService
    {
        private readonly long _limit;
        private readonly long _used;
        public List<long> Recorded { get; } = new();
        public CreditEntitlements(long limit, long used) { _limit = limit; _used = used; }

        public Task<bool> IsFeatureEnabledAsync(Guid organizationId, string featureCode, CancellationToken ct = default) => Task.FromResult(true);
        public Task EnsureWithinLimitAsync(Guid organizationId, string featureCode, long increment = 1, CancellationToken ct = default) =>
            _used + increment > _limit ? throw new EntitlementException(featureCode, _limit, _used, "AI credits used up.") : Task.CompletedTask;
        public Task RecordUsageAsync(Guid organizationId, string featureCode, long delta, Guid? actorUserId = null, string? note = null, CancellationToken ct = default)
        {
            if (featureCode == FeatureCodes.OnPageAiCredits) Recorded.Add(delta);
            return Task.CompletedTask;
        }
        public Task<UsageSnapshot> GetSnapshotAsync(Guid organizationId, CancellationToken ct = default) => throw new NotSupportedException();
    }

    private sealed class FakeAssistant : ISeoCopyAssistant
    {
        private readonly SeoCopySuggestionDto? _result;
        public int Calls { get; private set; }
        public FakeAssistant(SeoCopySuggestionDto? result) => _result = result;
        public Task<SeoCopySuggestionDto?> SuggestAsync(SeoCopySuggestionRequest request, CancellationToken ct = default)
        {
            Calls++;
            return Task.FromResult(_result);
        }
    }

    private sealed class FakeResolver : IPageFetcherResolver, IPageFetcher
    {
        public IPageFetcher Resolve(WebsiteRenderMode mode) => this;
        public Task<FetchedPage> FetchAsync(string url, CancellationToken ct = default) =>
            Task.FromResult(new FetchedPage(url, 200, "<html><title>Old</title></html>", null));
    }

    private sealed class FakeFindings : ISeoFindingRepository
    {
        public Task<SeoFindingRow?> GetByIdAsync(Guid o, Guid w, Guid f, CancellationToken ct = default) =>
            Task.FromResult<SeoFindingRow?>(o == Org && w == Site && f == Finding
                ? new SeoFindingRow { Id = f, RuleCode = "SEO_TITLE_MISSING", Url = "https://example.com/" }
                : null);

        public Task UpsertAsync(Guid o, Guid w, Guid? j, string r, int c, int s, string u, string? e, string d, string f, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<IReadOnlyList<SeoFindingRow>> ListAsync(Guid o, Guid w, SeoCategory? c, SeoSeverity? s, FindingStatus? st, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<SeoFindingRow?> UpdateStatusAsync(Guid o, Guid w, Guid f, FindingStatus s, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<IReadOnlyList<SeoSeverityCountRow>> GetCurrentSeverityCountsAsync(Guid o, Guid w, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<IReadOnlyList<SeoTopRuleRow>> GetTopRulesAsync(Guid o, Guid w, int take, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<IReadOnlyList<SeoTopPageRow>> GetTopPagesAsync(Guid o, Guid w, int take, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<IReadOnlyList<SeoFindingRow>> ListRecentCurrentAsync(Guid o, Guid w, int take, CancellationToken ct = default) => throw new NotSupportedException();
    }
}

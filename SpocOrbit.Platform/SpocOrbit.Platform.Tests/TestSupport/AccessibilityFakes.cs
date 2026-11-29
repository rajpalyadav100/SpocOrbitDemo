using SpocOrbit.Platform.Application.Accessibility;
using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.Accessibility;
using SpocOrbit.Platform.Application.Models.Billing;
using SpocOrbit.Platform.Application.Models.Crawl;
using SpocOrbit.Platform.Application.Models.Websites;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Application.Ports.Out;
using SpocOrbit.Platform.Domain.Abstractions;
using SpocOrbit.Platform.Domain.Entities.Crawling;
using SpocOrbit.Platform.Domain.Entities.Websites;
using SpocOrbit.Platform.Domain.Enum;

namespace SpocOrbit.Platform.Tests.TestSupport;

// Hand-written in-memory fakes shared by the BE-A11Y-001 tests (the repo uses no mocking library).

internal sealed class FakeA11yFindingRepo : IAccessibilityFindingRepository
{
    public readonly List<A11yFindingDraft> Upserts = new();
    public readonly List<(Guid Job, string Url, IReadOnlyCollection<string> Keep)> StaleCalls = new();
    public readonly Dictionary<(Guid Org, Guid Website, Guid Id), A11yFindingRow> Rows = new();
    public List<A11ySummaryGroupRow> Groups = new();

    public Task UpsertAsync(Guid organizationId, Guid websiteId, Guid? crawlJobId, A11yFindingDraft draft, CancellationToken ct = default)
    {
        Upserts.Add(draft);
        return Task.CompletedTask;
    }

    public Task DeleteStaleForPageAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, string url,
        IReadOnlyCollection<string> keepFingerprints, CancellationToken ct = default)
    {
        StaleCalls.Add((crawlJobId, url, keepFingerprints));
        return Task.CompletedTask;
    }

    public Task<(IReadOnlyList<A11yFindingRow> Items, long TotalCount)> ListPagedAsync(Guid organizationId, Guid websiteId,
        A11yFindingFilter filter, PageRequest page, CancellationToken ct = default) => throw new NotSupportedException();

    public Task<A11yFindingSummary> GetCountsAsync(Guid organizationId, Guid websiteId, Guid? crawlJobId, CancellationToken ct = default) =>
        throw new NotSupportedException();

    public Task<A11yFindingRow?> GetByIdAsync(Guid organizationId, Guid websiteId, Guid findingId, CancellationToken ct = default) =>
        Task.FromResult(Rows.GetValueOrDefault((organizationId, websiteId, findingId)));

    public Task<A11yFindingRow?> GetDetailAsync(Guid organizationId, Guid websiteId, Guid findingId, CancellationToken ct = default) =>
        Task.FromResult(Rows.GetValueOrDefault((organizationId, websiteId, findingId)));

    public Task<IReadOnlyList<A11ySummaryGroupRow>> GetSummaryGroupsAsync(Guid organizationId, Guid websiteId, Guid crawlJobId,
        CancellationToken ct = default) => Task.FromResult<IReadOnlyList<A11ySummaryGroupRow>>(Groups);

    public Task<IReadOnlyList<A11yTopRuleRow>> GetTopRulesAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, int take,
        CancellationToken ct = default) => Task.FromResult<IReadOnlyList<A11yTopRuleRow>>(Array.Empty<A11yTopRuleRow>());

    public Task<A11yFindingRow?> UpdateStatusAsync(Guid organizationId, Guid websiteId, Guid findingId, FindingStatus status,
        CancellationToken ct = default) => throw new NotSupportedException();
}

internal sealed class FakeA11yPages : IAccessibilityPageRepository
{
    public readonly List<(Guid PageId, string Status, string? ErrorCode, int? Violations, int? Incomplete)> Results = new();
    public List<A11yPageStatusCountRow> StatusCounts = new();

    public Task SetScanResultAsync(Guid crawlPageId, string status, int? durationMs, int? violationCount, int? incompleteCount,
        string? errorCode, string? axeVersion, DateTimeOffset? scannedAt, CancellationToken ct = default)
    {
        Results.Add((crawlPageId, status, errorCode, violationCount, incompleteCount));
        return Task.CompletedTask;
    }

    public Task<(IReadOnlyList<A11yPageRow> Items, long TotalCount)> ListAsync(Guid organizationId, Guid websiteId, Guid crawlJobId,
        string? status, PageRequest page, CancellationToken ct = default) => throw new NotSupportedException();

    public Task<IReadOnlyList<A11yPageStatusCountRow>> GetStatusCountsAsync(Guid organizationId, Guid websiteId, Guid crawlJobId,
        CancellationToken ct = default) => Task.FromResult<IReadOnlyList<A11yPageStatusCountRow>>(StatusCounts);

    public Task<A11yScanMetaRow?> GetScanMetaAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, CancellationToken ct = default) =>
        Task.FromResult<A11yScanMetaRow?>(null);
}

internal sealed class FakeRuleCatalog : IAccessibilityRuleCatalog
{
    private readonly AccessibilityRuleSet _set;
    public FakeRuleCatalog(AccessibilityRuleSet set) => _set = set;
    public Task<AccessibilityRuleSet> GetAsync(CancellationToken ct = default) => Task.FromResult(_set);

    public static AccessibilityRuleInfo Rule(string axeId, string code, string title = "Title", string level = "AA",
        string principle = "Perceivable", bool alwaysManual = false, A11ySeverity? defaultSeverity = null, bool bestPractice = false) =>
        new(axeId, code, title, $"{title} description", defaultSeverity, bestPractice ? Array.Empty<string>() : new[] { "1.4.3" },
            bestPractice ? null : level, bestPractice ? null : principle, bestPractice, alwaysManual, true,
            $"https://dequeuniversity.com/rules/axe/4.13/{axeId}", null);
}

/// <summary>Owns one website in <see cref="OrganizationId"/>; any other organization gets null (not found).</summary>
internal sealed class FakeWebsiteRepo : IWebsiteRepository
{
    public Guid OrganizationId { get; }
    public Guid WebsiteId { get; }
    public int VerificationStatus { get; }

    public FakeWebsiteRepo(Guid organizationId, Guid websiteId, bool verified = true)
    {
        OrganizationId = organizationId;
        WebsiteId = websiteId;
        VerificationStatus = (int)(verified ? WebsiteVerificationStatus.Verified : WebsiteVerificationStatus.Pending);
    }

    public Task<WebsiteRow?> GetAsync(Guid organizationId, Guid websiteId, CancellationToken ct = default) =>
        Task.FromResult<WebsiteRow?>(organizationId == OrganizationId && websiteId == WebsiteId
            ? new WebsiteRow { Id = WebsiteId, OrganizationId = OrganizationId, Name = "Example", Url = "https://example.com", VerificationStatus = VerificationStatus }
            : null);

    public Task AddAsync(Website website, CancellationToken ct = default) => throw new NotSupportedException();
    public Task<IReadOnlyList<WebsiteRow>> ListAsync(Guid organizationId, bool includeArchived, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<WebsiteRow>>(organizationId == OrganizationId
            ? new[] { new WebsiteRow { Id = WebsiteId, OrganizationId = OrganizationId, Name = "Example", VerificationStatus = VerificationStatus } }
            : Array.Empty<WebsiteRow>());
    public Task<bool> UrlExistsAsync(Guid organizationId, string url, Guid? excludeWebsiteId, CancellationToken ct = default) => throw new NotSupportedException();
    public Task UpdateAsync(Guid organizationId, Guid websiteId, string name, string url, int status, int verificationStatus, CancellationToken ct = default) => throw new NotSupportedException();
    public Task UpdateVerificationStatusAsync(Guid organizationId, Guid websiteId, int verificationStatus, CancellationToken ct = default) => throw new NotSupportedException();
    public Task UpdateRenderModeAsync(Guid organizationId, Guid websiteId, int renderMode, CancellationToken ct = default) => throw new NotSupportedException();
    public Task<int> CountActiveAsync(Guid organizationId, CancellationToken ct = default) => throw new NotSupportedException();
    public Task DeleteAsync(Guid organizationId, Guid websiteId, CancellationToken ct = default) => throw new NotSupportedException();
}

internal sealed class FakeEntitlements : IEntitlementService
{
    private readonly bool _enabled;
    public int Calls { get; private set; }
    public FakeEntitlements(bool enabled) => _enabled = enabled;

    public Task<bool> IsFeatureEnabledAsync(Guid organizationId, string featureCode, CancellationToken ct = default)
    {
        Calls++;
        return Task.FromResult(_enabled);
    }

    public Task EnsureWithinLimitAsync(Guid organizationId, string featureCode, long increment = 1, CancellationToken ct = default) => throw new NotSupportedException();
    public Task RecordUsageAsync(Guid organizationId, string featureCode, long delta, Guid? actorUserId = null, string? note = null, CancellationToken ct = default) => throw new NotSupportedException();
    public Task<UsageSnapshot> GetSnapshotAsync(Guid organizationId, CancellationToken ct = default) => throw new NotSupportedException();
}

internal sealed class FakeCrawlJobs : ICrawlJobRepository
{
    private readonly List<CrawlJobRow> _jobs;
    public FakeCrawlJobs(params CrawlJobRow[] jobs) => _jobs = jobs.ToList();

    public Task<CrawlJobRow?> GetAsync(Guid organizationId, Guid jobId, CancellationToken ct = default) =>
        Task.FromResult(_jobs.FirstOrDefault(j => j.OrganizationId == organizationId && j.Id == jobId));

    public Task<IReadOnlyList<CrawlJobRow>> ListByWebsiteAsync(Guid organizationId, Guid websiteId, int limit, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<CrawlJobRow>>(_jobs.Where(j => j.OrganizationId == organizationId && j.WebsiteId == websiteId).ToList());

    public Task AddAsync(CrawlJob job, CancellationToken ct = default) => throw new NotSupportedException();
    public Task<CrawlJobRow?> GetByIdempotencyKeyAsync(Guid websiteId, string idempotencyKey, CancellationToken ct = default) => throw new NotSupportedException();
    public Task<CrawlJobRow?> GetActiveByWebsiteAsync(Guid websiteId, CancellationToken ct = default) => throw new NotSupportedException();
    public Task<CrawlJobRow?> GetLatestByWebsiteAsync(Guid organizationId, Guid websiteId, CancellationToken ct = default) =>
        Task.FromResult(_jobs.Where(j => j.OrganizationId == organizationId && j.WebsiteId == websiteId).OrderByDescending(j => j.RequestedAt).FirstOrDefault());
    public Task<CrawlJobRow?> GetLatestCompletedByWebsiteAsync(Guid organizationId, Guid websiteId, CancellationToken ct = default) =>
        Task.FromResult(_jobs.Where(j => j.OrganizationId == organizationId && j.WebsiteId == websiteId && j.Status == (int)CrawlJobStatus.Completed)
            .OrderByDescending(j => j.CompletedAt).FirstOrDefault());
    public Task<int> TransitionStatusAsync(Guid jobId, int expectedFrom, int to, DateTimeOffset? startedAt, DateTimeOffset? completedAt, string? error, Guid? leaseOwner, CancellationToken ct = default) => throw new NotSupportedException();
    public Task<CrawlJobRow?> ClaimNextPendingAsync(DateTimeOffset startedAt, int leaseSeconds, int staleMinutes, CancellationToken ct = default) => throw new NotSupportedException();
    public Task SetPagesCrawledAsync(Guid jobId, int pagesCrawled, Guid? leaseOwner, CancellationToken ct = default) => throw new NotSupportedException();
}

internal sealed class FixedClock : IClock
{
    public DateTimeOffset UtcNow { get; } = new(2026, 11, 1, 12, 0, 0, TimeSpan.Zero);
}

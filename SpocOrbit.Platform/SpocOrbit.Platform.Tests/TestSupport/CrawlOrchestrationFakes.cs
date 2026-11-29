using SpocOrbit.Platform.Application.Models.Billing;
using SpocOrbit.Platform.Application.Models.Crawl;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Application.Ports.Out;
using SpocOrbit.Platform.Domain.Constants;
using SpocOrbit.Platform.Domain.Entities.Crawling;
using SpocOrbit.Platform.Domain.Exceptions;

namespace SpocOrbit.Platform.Tests.TestSupport;

/// <summary>In-memory fakes for the DG-ON-002 crawl orchestration tests (no DB, no network).</summary>
internal sealed class FakeCrawlConfigRepo : ICrawlConfigurationRepository
{
    public readonly List<CrawlConfigurationRow> Rows = new();

    public CrawlConfigurationRow Seed(Guid org, Guid websiteId, Action<CrawlConfigurationRow>? configure = null)
    {
        var row = new CrawlConfigurationRow
        {
            Id = Guid.NewGuid(), OrganizationId = org, WebsiteId = websiteId, Name = "Saved",
            MaxPages = 100, MaxDepth = 3, TimeLimitSeconds = 600, MaxPageSizeBytes = 1_048_576, MaxConcurrency = 4,
            RequestsPerHostSecond = 2m, DiscoverHomepage = true, DiscoverSitemap = true, DiscoverSeedUrls = true,
            RespectRobotsTxt = true, FollowRedirects = true, RuleSetVersion = "1.0.0"
        };
        configure?.Invoke(row);
        Rows.Add(row);
        return row;
    }

    public Task<CrawlConfigurationRow?> GetByWebsiteAsync(Guid organizationId, Guid websiteId, CancellationToken ct = default) =>
        Task.FromResult(Rows.FirstOrDefault(r => r.OrganizationId == organizationId && r.WebsiteId == websiteId));

    public Task<CrawlConfigurationRow?> GetAsync(Guid organizationId, Guid configurationId, CancellationToken ct = default) =>
        Task.FromResult(Rows.FirstOrDefault(r => r.OrganizationId == organizationId && r.Id == configurationId));

    public Task UpsertAsync(CrawlConfiguration c, CancellationToken ct = default)
    {
        Rows.RemoveAll(r => r.WebsiteId == c.WebsiteId && r.OrganizationId == c.OrganizationId);
        Rows.Add(new CrawlConfigurationRow
        {
            Id = c.Id, OrganizationId = c.OrganizationId, WebsiteId = c.WebsiteId, Name = c.Name, MaxPages = c.MaxPages,
            MaxDepth = c.MaxDepth, TimeLimitSeconds = c.TimeLimitSeconds, MaxPageSizeBytes = c.MaxPageSizeBytes,
            MaxConcurrency = c.MaxConcurrency, RequestsPerHostSecond = c.RequestsPerHostSecond,
            DiscoverHomepage = c.DiscoverHomepage, DiscoverSitemap = c.DiscoverSitemap, DiscoverSeedUrls = c.DiscoverSeedUrls,
            SeedUrlsJson = c.SeedUrlsJson, AllowedDomainsJson = c.AllowedDomainsJson, RespectRobotsTxt = c.RespectRobotsTxt,
            FollowRedirects = c.FollowRedirects, RuleSetVersion = c.RuleSetVersion, PostCrawlModulesJson = c.PostCrawlModulesJson
        });
        return Task.CompletedTask;
    }
}

internal sealed class FakePlanEntitlements : IEntitlementService
{
    private readonly long? _maxPages;
    public FakePlanEntitlements(long? maxPagesPerWebsite = null) => _maxPages = maxPagesPerWebsite;

    /// <summary>GAP-14: false simulates a plan without (or with a disabled) max_pages_per_website row.</summary>
    public bool PagesPerWebsiteEnabled { get; set; } = true;
    /// <summary>GAP-14: optional onpage_pages_per_month quota; null = not metered (the default for existing tests).</summary>
    public long? PagesPerMonthLimit { get; set; }
    public long PagesPerMonthUsed { get; set; }

    public Task<bool> IsFeatureEnabledAsync(Guid organizationId, string featureCode, CancellationToken ct = default) =>
        Task.FromResult(featureCode != FeatureCodes.MaxPagesPerWebsite || PagesPerWebsiteEnabled);
    /// <summary>BILL-XXX: optional monthly_scans quota; null = not metered (the default for existing tests).</summary>
    public long? MonthlyScansLimit { get; set; }
    public long MonthlyScansUsed { get; private set; }

    public Task EnsureWithinLimitAsync(Guid organizationId, string featureCode, long increment = 1, CancellationToken ct = default)
    {
        if (featureCode == FeatureCodes.MonthlyScans && MonthlyScansLimit is { } limit && MonthlyScansUsed + increment > limit)
            throw new EntitlementException(featureCode, limit, MonthlyScansUsed, "Monthly scan limit reached.");
        if (featureCode == FeatureCodes.OnPagePagesPerMonth && PagesPerMonthLimit is { } pages && PagesPerMonthUsed + increment > pages)
            throw new EntitlementException(featureCode, pages, PagesPerMonthUsed, "Monthly crawled-page limit reached.");
        return Task.CompletedTask;
    }

    public Task RecordUsageAsync(Guid organizationId, string featureCode, long delta, Guid? actorUserId = null, string? note = null, CancellationToken ct = default)
    {
        if (featureCode == FeatureCodes.MonthlyScans)
            MonthlyScansUsed += delta;
        if (featureCode == FeatureCodes.OnPagePagesPerMonth)
            PagesPerMonthUsed += delta;
        return Task.CompletedTask;
    }

    public Task<UsageSnapshot> GetSnapshotAsync(Guid organizationId, CancellationToken ct = default)
    {
        var items = new List<UsageItem>();
        // GAP-03: null limit = enabled row without a limit (unlimited); PagesPerWebsiteEnabled = false = no row (fail-closed lookup).
        if (PagesPerWebsiteEnabled)
            items.Add(new UsageItem(FeatureCodes.MaxPagesPerWebsite, _maxPages, 0, _maxPages, true, false));
        if (PagesPerMonthLimit is { } pages)
            items.Add(new UsageItem(FeatureCodes.OnPagePagesPerMonth, pages, PagesPerMonthUsed, Math.Max(0, pages - PagesPerMonthUsed), true,
                PagesPerMonthUsed >= pages));
        return Task.FromResult(new UsageSnapshot(organizationId, items));
    }
}

internal sealed class FakeCrawlRunRepo : ICrawlRunRepository
{
    /// <summary>Number of status polls that still report Running; later polls report Cancelled.</summary>
    public int RunningPolls = int.MaxValue;
    public int Polls;
    public int Resets;
    public (int Discovered, int Queued, int Crawled, int Skipped, int Failed)? Last;
    public readonly List<CrawlJobRow> Jobs = new();

    public Task<int?> GetStatusAsync(Guid organizationId, Guid jobId, CancellationToken ct = default)
    {
        Polls++;
        return Task.FromResult<int?>(Polls > RunningPolls ? 4 : 1);
    }

    /// <summary>GAP-15: false simulates a reset by a runner whose lease was already reclaimed.</summary>
    public bool ResetResult = true;
    /// <summary>GAP-15: heartbeats that still own the lease; later heartbeats report the lease as lost.</summary>
    public int OwnedHeartbeats = int.MaxValue;
    public int Heartbeats;

    public Task<bool> ResetRunAsync(Guid organizationId, Guid jobId, Guid? leaseOwner, CancellationToken ct = default)
    {
        Resets++;
        return Task.FromResult(ResetResult);
    }

    public Task<bool> UpdateProgressAsync(Guid organizationId, Guid jobId, Guid? leaseOwner, int leaseSeconds,
        int discovered, int queued, int crawled, int skipped, int failed, DateTimeOffset now, CancellationToken ct = default)
    {
        var owned = Interlocked.Increment(ref Heartbeats) <= OwnedHeartbeats;
        if (owned)
        {
            Last = (discovered, queued, crawled, skipped, failed);
        }
        return Task.FromResult(owned);
    }

    /// <summary>DG-CRAWL-XXX: last metrics written; the final write of a run carries the stop reason.</summary>
    public CrawlRunMetrics? LastMetrics;

    public Task SaveRunMetricsAsync(Guid organizationId, Guid jobId, Guid? leaseOwner, CrawlRunMetrics metrics, CancellationToken ct = default)
    {
        LastMetrics = metrics;
        return Task.CompletedTask;
    }

    public Task<CrawlJobRow?> GetDetailAsync(Guid organizationId, Guid jobId, CancellationToken ct = default) =>
        Task.FromResult(Jobs.FirstOrDefault(j => j.OrganizationId == organizationId && j.Id == jobId));

    public Task<(IReadOnlyList<CrawlJobRow> Items, long TotalCount)> ListPagedAsync(Guid organizationId, Guid websiteId, int page, int pageSize,
        CancellationToken ct = default)
    {
        var all = Jobs.Where(j => j.OrganizationId == organizationId && j.WebsiteId == websiteId).OrderByDescending(j => j.RequestedAt).ToList();
        IReadOnlyList<CrawlJobRow> items = all.Skip((page - 1) * pageSize).Take(pageSize).ToList();
        return Task.FromResult((items, (long)all.Count));
    }

    public Task<int> RequeueStaleRunningAsync(DateTimeOffset staleBefore, CancellationToken ct = default) => Task.FromResult(0);
}

internal sealed class FakeTextResourceFetcher : ITextResourceFetcher
{
    public readonly Dictionary<string, (int Status, string Text)> Responses = new(StringComparer.OrdinalIgnoreCase);
    public readonly List<string> Requested = new();

    public Task<FetchedText> FetchTextAsync(string url, int maxBytes, CancellationToken ct = default)
    {
        lock (Requested) Requested.Add(url);
        return Task.FromResult(Responses.TryGetValue(url, out var r)
            ? new FetchedText(url, r.Status, r.Text, null)
            : new FetchedText(url, 404, null, null));
    }
}

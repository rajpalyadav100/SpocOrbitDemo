using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.Crawl;
using SpocOrbit.Platform.Application.Models.LinksImages;
using SpocOrbit.Platform.Application.Ports.Out;
using SpocOrbit.Platform.Application.Seo.Links;
using SpocOrbit.Platform.Domain.Enum;

namespace SpocOrbit.Platform.Tests.TestSupport;

/// <summary>DG-ON-007 in-memory fakes (no DB, no network): a repository that honours the idempotency contract (occurrences unique per audit, findings unique by
/// fingerprint, one active run per audit) and a scripted fetcher that records every request.</summary>
internal sealed class FakeLinksImagesRepo : ILinksImagesRepository
{
    private readonly Guid _org;
    private readonly Guid _site;
    private readonly Guid _job;
    private readonly HashSet<string> _hashes = new();

    public readonly List<LinkPage> Pages = new();
    public readonly List<LinksImagesFactsRow> Facts = new();
    public readonly List<LinkRecord> Links = new();
    public readonly List<ImageRecord> Images = new();
    public readonly List<LinksImagesRunRow> Runs = new();

    /// <summary>fingerprint -> (rule code, status 0=Open 1=Resolved 2=Ignored).</summary>
    public readonly Dictionary<string, (string RuleCode, int Status)> Findings = new();

    /// <summary>GAP-18: unified status by rule code, written by <see cref="FakeIssueStatusService"/>.</summary>
    public readonly Dictionary<string, string> ReviewStatuses = new();

    public int UpsertCalls;

    public FakeLinksImagesRepo(Guid org, Guid site, Guid job)
    {
        _org = org;
        _site = site;
        _job = job;
    }

    public Task<int> CountPagesWithFactsAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, CancellationToken ct = default) => Task.FromResult(Facts.Count);

    public Task<(Guid Id, bool Created)> TryEnqueueAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, DateTimeOffset now, string ruleSetVersion,
        CancellationToken ct = default)
    {
        var active = Runs.FirstOrDefault(r => r.Status is "Pending" or "Running");
        if (active is not null) return Task.FromResult((active.Id, false));
        var run = new LinksImagesRunRow { Id = Guid.NewGuid(), CrawlJobId = crawlJobId, RuleSetVersion = ruleSetVersion, Status = "Pending", RequestedAt = now };
        Runs.Add(run);
        return Task.FromResult((run.Id, true));
    }

    public Task<LinksImagesWorkItem?> ClaimNextAsync(DateTimeOffset now, DateTimeOffset leaseCutoff, CancellationToken ct = default)
    {
        var run = Runs.FirstOrDefault(r => r.Status == "Pending");
        if (run is null) return Task.FromResult<LinksImagesWorkItem?>(null);
        run.Status = "Running";
        run.StartedAt = now;
        return Task.FromResult<LinksImagesWorkItem?>(new LinksImagesWorkItem { Id = run.Id, OrganizationId = _org, WebsiteId = _site, CrawlJobId = run.CrawlJobId });
    }

    public Task UpdateProgressAsync(Guid runId, string phase, int linksTotal, int linksChecked, int imagesTotal, int imagesChecked, DateTimeOffset now,
        CancellationToken ct = default)
    {
        Runs.First(r => r.Id == runId).Phase = phase;
        return Task.CompletedTask;
    }

    public Task CompleteAsync(Guid runId, string status, int issueCount, string resultsJson, DateTimeOffset completedAt, CancellationToken ct = default)
    {
        var run = Runs.First(r => r.Id == runId);
        (run.Status, run.IssueCount, run.ResultsJson, run.CompletedAt) = (status, issueCount, resultsJson, completedAt);
        return Task.CompletedTask;
    }

    public Task FailAsync(Guid runId, string errorCode, DateTimeOffset completedAt, CancellationToken ct = default)
    {
        var run = Runs.First(r => r.Id == runId);
        (run.Status, run.CompletedAt) = ("Failed", completedAt);
        return Task.CompletedTask;
    }

    public Task<LinksImagesRunRow?> GetLatestCompletedAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, CancellationToken ct = default) =>
        Task.FromResult(organizationId != _org ? null : Runs.Where(r => r.CrawlJobId == crawlJobId && r.Status is "Completed" or "CompletedWithErrors")
            .OrderByDescending(r => r.CompletedAt).FirstOrDefault());

    public Task<LinksImagesRunRow?> GetActiveAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, CancellationToken ct = default) =>
        Task.FromResult(Runs.FirstOrDefault(r => r.Status is "Pending" or "Running"));

    public Task<IReadOnlyList<LinksImagesRunRow>> ListLatestPerAuditAsync(Guid organizationId, Guid websiteId, int take, CancellationToken ct = default) =>
        // GAP-11: like the SQL, the latest completed run per audit, newest first (so an earlier audit can be found for the change figures).
        Task.FromResult<IReadOnlyList<LinksImagesRunRow>>(Runs.Where(r => r.Status is "Completed" or "CompletedWithErrors")
            .GroupBy(r => r.CrawlJobId).Select(g => g.OrderByDescending(r => r.CompletedAt).First())
            .OrderByDescending(r => r.CompletedAt).Take(take).ToList());

    public Task<IReadOnlyList<LinkPage>> LoadPagesAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, int max, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<LinkPage>>(Pages.Take(max).ToList());

    public Task<IReadOnlyList<LinksImagesFactsRow>> LoadFactsBatchAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, Guid? afterPageId, int take,
        CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<LinksImagesFactsRow>>(Facts.OrderBy(f => f.CrawlPageId).Where(f => afterPageId is null || f.CrawlPageId.CompareTo(afterPageId.Value) > 0).Take(take).ToList());

    public Task InsertLinksAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, IReadOnlyList<LinksImagesLinkInsert> rows, DateTimeOffset now,
        CancellationToken ct = default)
    {
        foreach (var r in rows)
        {
            if (!_hashes.Add(r.OccurrenceHash)) continue; // unique (crawl job, occurrence hash)
            Links.Add(new LinkRecord
            {
                Id = Guid.NewGuid(), SourcePageId = r.CrawlPageId, SourceUrl = Pages.First(p => p.CrawlPageId == r.CrawlPageId).Url, TargetUrl = r.TargetUrl,
                NormalizedTarget = r.NormalizedTarget, TargetPageId = r.TargetPageId, LinkType = r.LinkType, Anchor = r.AnchorText, Nofollow = r.IsNofollow,
                CheckStatus = r.CheckStatus, HttpStatus = r.HttpStatus, FinalUrl = r.FinalUrl, Hops = r.Hops, IsBroken = r.IsBroken
            });
        }
        return Task.CompletedTask;
    }

    public Task InsertImagesAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, IReadOnlyList<LinksImagesImageInsert> rows, DateTimeOffset now,
        CancellationToken ct = default)
    {
        foreach (var r in rows)
        {
            if (!_hashes.Add(r.OccurrenceHash)) continue;
            Images.Add(new ImageRecord
            {
                Id = Guid.NewGuid(), PageId = r.CrawlPageId, PageUrl = Pages.First(p => p.CrawlPageId == r.CrawlPageId).Url, ImageUrl = r.NormalizedUrl,
                AltText = r.AltText, IsDecorativeCandidate = r.IsDecorative, WidthAttribute = r.Width, HeightAttribute = r.Height, Status = ImageCheckStatuses.NotChecked
            });
        }
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<string>> ListUncheckedLinkTargetsAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, int take, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<string>>(Links.Where(l => l.LinkType == LinkTypes.Internal && l.CheckStatus == LinkCheckStatuses.NotChecked)
            .Select(l => l.NormalizedTarget!).Distinct().Take(take).ToList());

    public Task<IReadOnlyList<string>> ListUncheckedImageUrlsAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, int take, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<string>>(Images.Where(i => i.Status == ImageCheckStatuses.NotChecked).Select(i => i.ImageUrl).Distinct().Take(take).ToList());

    public Task SaveLinkChecksAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, IReadOnlyList<LinksImagesLinkCheckSave> results, CancellationToken ct = default)
    {
        foreach (var r in results)
        {
            foreach (var l in Links.Where(l => l.LinkType == LinkTypes.Internal && l.CheckStatus == LinkCheckStatuses.NotChecked && l.NormalizedTarget == r.NormalizedTarget))
            {
                (l.CheckStatus, l.HttpStatus, l.FinalUrl, l.Hops, l.IsBroken) = (r.CheckStatus, r.HttpStatus, r.FinalUrl, r.Hops, r.IsBroken);
            }
        }
        return Task.CompletedTask;
    }

    public Task SaveImageChecksAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, IReadOnlyList<LinksImagesImageCheckSave> results, CancellationToken ct = default)
    {
        foreach (var r in results)
        {
            foreach (var i in Images.Where(i => i.Status == ImageCheckStatuses.NotChecked && i.ImageUrl == r.NormalizedUrl))
            {
                (i.Status, i.HttpStatus, i.ContentType, i.FileSizeBytes, i.NaturalWidth, i.NaturalHeight) =
                    (r.Status, r.HttpStatus, r.ContentType, r.Bytes, r.NaturalWidth, r.NaturalHeight);
            }
        }
        return Task.CompletedTask;
    }

    public Task<(int LinksTotal, int LinksChecked, int ImagesTotal, int ImagesChecked)> CountProgressAsync(Guid organizationId, Guid websiteId, Guid crawlJobId,
        CancellationToken ct = default) =>
        Task.FromResult((Links.Count(l => l.LinkType == LinkTypes.Internal), Links.Count(l => l.LinkType == LinkTypes.Internal && l.CheckStatus != 0), Images.Count,
            Images.Count(i => i.Status != 0)));

    public Task<IReadOnlyList<LinkRecord>> LoadLinksAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, int max, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<LinkRecord>>(Links.Take(max).ToList());

    public Task<IReadOnlyList<ImageRecord>> LoadImagesAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, int max, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<ImageRecord>>(Images.Take(max).ToList());

    public Task UpsertFindingAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, string ruleCode, string ruleVersion, int category, int severity, string url,
        string? evidence, string description, string fingerprint, CancellationToken ct = default)
    {
        UpsertCalls++;
        if (!Findings.ContainsKey(fingerprint)) Findings[fingerprint] = (ruleCode, 0); // a recurring finding is updated, never duplicated
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<LinksImagesFindingDateRow>> ListFindingDatesAsync(Guid organizationId, Guid websiteId, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<LinksImagesFindingDateRow>>(Findings.Values.Select(f => f.RuleCode).Distinct()
            .Select(code => new LinksImagesFindingDateRow { RuleCode = code, FirstSeenAt = DateTimeOffset.UnixEpoch, LastSeenAt = DateTimeOffset.UnixEpoch }).ToList());

    public Task<IReadOnlyList<LinksImagesRuleStatusRow>> ListRuleStatusesAsync(Guid organizationId, Guid websiteId, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<LinksImagesRuleStatusRow>>(Findings.Values.GroupBy(f => f.RuleCode).Select(g => new LinksImagesRuleStatusRow
        {
            RuleCode = g.Key, OpenCount = g.Count(f => f.Status == 0), ResolvedCount = g.Count(f => f.Status == 1), IgnoredCount = g.Count(f => f.Status == 2),
            ReviewStatus = ReviewStatuses.GetValueOrDefault(g.Key)
        }).ToList());

    public Task<int> SetRuleStatusAsync(Guid organizationId, Guid websiteId, string ruleCode, int status, CancellationToken ct = default)
    {
        var keys = Findings.Where(kv => kv.Value.RuleCode == ruleCode && kv.Value.Status is 0 or 2).Select(kv => kv.Key).ToList();
        foreach (var k in keys) Findings[k] = (ruleCode, status);
        return Task.FromResult(keys.Count);
    }

    // Listings and keyset exports are SQL-only concerns (covered by the repository SQL, not by in-memory tests).
    public Task<PagedResult<LinksImagesLinkRow>> ListLinksAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, LinksImagesLinkFilter filter, int offset, int take,
        CancellationToken ct = default) => throw new NotSupportedException();

    public Task<IReadOnlyList<LinksImagesLinkRow>> ExportLinksBatchAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, LinksImagesLinkFilter filter, Guid? afterId,
        int take, CancellationToken ct = default) => throw new NotSupportedException();

    public Task<PagedResult<LinksImagesImageRow>> ListImagesAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, LinksImagesImageFilter filter,
        long largeImageBytes, int offset, int take, CancellationToken ct = default) => throw new NotSupportedException();

    public Task<IReadOnlyList<LinksImagesImageRow>> ExportImagesBatchAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, LinksImagesImageFilter filter,
        long largeImageBytes, Guid? afterId, int take, CancellationToken ct = default) => throw new NotSupportedException();
}

/// <summary>Scripted fetcher + resolver: <c>Respond</c> maps (url, call number for that url) to the page returned; every request is recorded.</summary>
internal sealed class ScriptedLinkFetcher : IPageFetcherResolver, ILimitedPageFetcher
{
    public readonly List<string> Requests = new();

    /// <summary>GAP-29: limits of every request, in order (shows whether image-header bytes were asked for).</summary>
    public readonly List<PageFetchLimits> Limits = new();

    public Func<string, int, FetchedPage> Respond { get; set; } = (url, _) => new FetchedPage(url, 200, null, null);

    public IPageFetcher Resolve(WebsiteRenderMode mode) => this;

    public Task<FetchedPage> FetchAsync(string url, CancellationToken ct = default) => FetchAsync(url, new PageFetchLimits(4096, true), ct);

    public Task<FetchedPage> FetchAsync(string url, PageFetchLimits limits, CancellationToken ct = default)
    {
        Requests.Add(url);
        Limits.Add(limits);
        var page = Respond(url, Requests.Count(r => r == url));
        // GAP-29: like the real fetcher, image bytes are only returned when the caller asked for them.
        return Task.FromResult(limits.ImagePrefixBytes > 0 ? page : page with { BodyPrefix = null });
    }

    public static FetchedPage Ok(string url, int status = 200, string? contentType = null, long? bytes = null, IReadOnlyList<string>? chain = null) =>
        new(url, status, null, null, null, contentType, chain, bytes);

    public static FetchedPage Failure(string url, FetchErrorKind kind) => new(url, null, null, "error", ErrorKind: kind);
}

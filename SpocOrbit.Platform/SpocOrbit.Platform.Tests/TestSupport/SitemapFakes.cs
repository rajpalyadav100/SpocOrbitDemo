using System.Text;
using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.AuditHistory;
using SpocOrbit.Platform.Application.Models.Crawl;
using SpocOrbit.Platform.Application.Models.Sitemap;
using SpocOrbit.Platform.Application.Ports.Out;
using SpocOrbit.Platform.Application.Seo.Sitemap;

namespace SpocOrbit.Platform.Tests.TestSupport;

/// <summary>BE-ON-008 in-memory fakes (no DB, no network): a repository that honours the idempotency contract (one file per URL, one URL row per sitemap and hash,
/// findings unique by fingerprint, one active run per audit) and a scripted text fetcher that records every request and the attempt number per URL.</summary>
internal sealed class ScriptedSitemapFetcher : ITextResourceFetcher
{
    private readonly Dictionary<string, int> _attempts = new(StringComparer.Ordinal);

    public readonly List<string> Requests = new();

    /// <summary>Answer for a URL and its zero-based attempt number. Default: 404.</summary>
    public Func<string, int, FetchedText> Respond { get; set; } = (url, _) => new FetchedText(url, 404, null, null);

    public Task<FetchedText> FetchTextAsync(string url, int maxBytes, CancellationToken ct = default)
    {
        lock (Requests)
        {
            Requests.Add(url);
            var attempt = _attempts.GetValueOrDefault(url);
            _attempts[url] = attempt + 1;
            return Task.FromResult(Respond(url, attempt));
        }
    }

    public int RequestsFor(string url) => Requests.Count(r => r == url);

    public static FetchedText Xml(string url, string xml, string contentType = "application/xml") =>
        new(url, 200, xml, null, FetchErrorKind.None, contentType, Encoding.UTF8.GetByteCount(xml));

    public static FetchedText Text(string url, string text) => new(url, 200, text, null, FetchErrorKind.None, "text/plain", Encoding.UTF8.GetByteCount(text));
}

internal sealed class FakeSitemapRepo : ISitemapAuditRepository
{
    private readonly Guid _org;
    private readonly Guid _site;

    public readonly List<SitemapCrawlPage> Pages = new();
    public readonly List<SitemapRunRow> Runs = new();

    /// <summary>sitemap URL -> (id, saved values).</summary>
    public readonly Dictionary<string, (Guid Id, SitemapAuditSave Save)> Audits = new(StringComparer.Ordinal);

    /// <summary>(sitemap id, URL hash) -> saved URL row.</summary>
    public readonly Dictionary<(Guid, string), SitemapUrlSave> Urls = new();

    /// <summary>fingerprint -> (rule code, url, evidence).</summary>
    public readonly Dictionary<string, (string RuleCode, string Url, string? Evidence)> Findings = new(StringComparer.Ordinal);

    public int UpsertFindingCalls;

    /// <summary>GAP-24: mirrored finding status per rule (0 open, 2 ignored) and the unified status per rule, written by FakeIssueStatusService.</summary>
    public readonly Dictionary<string, int> FindingStatuses = new();
    public readonly Dictionary<string, string> ReviewStatuses = new();

    public int MirrorRuleStatus(string ruleCode, int status)
    {
        FindingStatuses[ruleCode] = status;
        return Findings.Values.Count(f => f.RuleCode == ruleCode);
    }

    public Task<IReadOnlyList<OnPageRuleStatusRow>> ListRuleStatusesAsync(Guid organizationId, Guid websiteId, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<OnPageRuleStatusRow>>(Findings.Values.GroupBy(f => f.RuleCode).Select(g =>
        {
            var ignored = FindingStatuses.GetValueOrDefault(g.Key) == 2;
            return new OnPageRuleStatusRow
            {
                RuleCode = g.Key, OpenCount = ignored ? 0 : g.Count(), IgnoredCount = ignored ? g.Count() : 0, ReviewStatus = ReviewStatuses.GetValueOrDefault(g.Key)
            };
        }).ToList());

    public FakeSitemapRepo(Guid org, Guid site)
    {
        _org = org;
        _site = site;
    }

    public Task<(Guid Id, bool Created)> TryEnqueueAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, DateTimeOffset now, string ruleSetVersion,
        CancellationToken ct = default)
    {
        var active = Runs.FirstOrDefault(r => r.Status is "Pending" or "Running");
        if (active is not null) return Task.FromResult((active.Id, false));
        var run = new SitemapRunRow { Id = Guid.NewGuid(), CrawlJobId = crawlJobId, RuleSetVersion = ruleSetVersion, Status = "Pending", RequestedAt = now };
        Runs.Add(run);
        return Task.FromResult((run.Id, true));
    }

    public Task<SitemapWorkItem?> ClaimNextAsync(DateTimeOffset now, DateTimeOffset leaseCutoff, CancellationToken ct = default)
    {
        var run = Runs.FirstOrDefault(r => r.Status == "Pending");
        if (run is null) return Task.FromResult<SitemapWorkItem?>(null);
        run.Status = "Running";
        run.StartedAt = now;
        return Task.FromResult<SitemapWorkItem?>(new SitemapWorkItem { Id = run.Id, OrganizationId = _org, WebsiteId = _site, CrawlJobId = run.CrawlJobId });
    }

    public Task UpdateProgressAsync(Guid runId, string phase, int sitemapCount, DateTimeOffset now, CancellationToken ct = default)
    {
        Runs.First(r => r.Id == runId).Phase = phase;
        return Task.CompletedTask;
    }

    public Task CompleteAsync(Guid runId, string status, int sitemapCount, int issueCount, string resultsJson, DateTimeOffset completedAt, CancellationToken ct = default)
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

    public Task<SitemapRunRow?> GetLatestCompletedAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, CancellationToken ct = default) =>
        Task.FromResult(organizationId != _org ? null : Runs.Where(r => r.Status is "Completed" or "CompletedWithErrors").OrderByDescending(r => r.CompletedAt).FirstOrDefault());

    public Task<SitemapRunRow?> GetActiveAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, CancellationToken ct = default) =>
        Task.FromResult(organizationId != _org ? null : Runs.FirstOrDefault(r => r.Status is "Pending" or "Running"));

    public Task<IReadOnlyList<SitemapCrawlPage>> LoadCrawlPagesAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, int max, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<SitemapCrawlPage>>(Pages.Take(max).ToList());

    public Task<Guid> UpsertAuditAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, SitemapAuditSave audit, DateTimeOffset now, CancellationToken ct = default)
    {
        var id = Audits.TryGetValue(audit.Url, out var existing) ? existing.Id : Guid.NewGuid();
        Audits[audit.Url] = (id, audit);
        return Task.FromResult(id);
    }

    public Task UpsertUrlsAsync(Guid organizationId, Guid websiteId, Guid sitemapAuditId, IReadOnlyList<SitemapUrlSave> rows, DateTimeOffset now, CancellationToken ct = default)
    {
        foreach (var r in rows) Urls[(sitemapAuditId, r.UrlHash)] = r;
        return Task.CompletedTask;
    }

    public Task UpsertFindingAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, string ruleCode, string ruleVersion, int category, int severity, string url,
        string? evidence, string description, string fingerprint, CancellationToken ct = default)
    {
        UpsertFindingCalls++;
        Findings[fingerprint] = (ruleCode, url, evidence);
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<SitemapFindingDateRow>> ListFindingDatesAsync(Guid organizationId, Guid websiteId, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<SitemapFindingDateRow>>(Array.Empty<SitemapFindingDateRow>());

    public Task<SitemapTotalsRow> GetTotalsAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, CancellationToken ct = default) =>
        Task.FromResult(new SitemapTotalsRow
        {
            SitemapCount = Audits.Count,
            IndexCount = Audits.Values.Count(a => a.Save.Type == SitemapFileTypes.Index),
            FileCount = Audits.Values.Count(a => a.Save.Type == SitemapFileTypes.UrlSet),
            TotalUrls = Urls.Count,
            ValidUrls = Urls.Values.Count(u => u.ValidationStatus == "Valid"),
            WarningUrls = Urls.Values.Count(u => u.ValidationStatus == "Warning"),
            ErrorUrls = Urls.Values.Count(u => u.ValidationStatus == "Invalid"),
            MatchedUrls = Urls.Values.Count(u => u.IsFoundInCrawl == true),
            SitemapOnlyUrls = Urls.Values.Count(u => u.IsFoundInCrawl == false)
        });

    private SitemapAuditRow ToRow(string url, Guid id, SitemapAuditSave s) => new()
    {
        Id = id, SitemapUrl = url, SitemapType = s.Type, ParentSitemapId = s.ParentId,
        ParentSitemapUrl = s.ParentId is { } p ? Audits.FirstOrDefault(a => a.Value.Id == p).Key : null,
        TotalUrls = s.TotalUrls, ValidUrls = s.ValidUrls, WarningCount = s.WarningUrls, ErrorCount = s.InvalidUrls, ValidationStatus = s.ValidationStatus,
        ProcessingStatus = s.AuditStatus, HttpStatusCode = s.HttpStatus, ContentType = s.ContentType, FileSizeBytes = s.Bytes, DiscoverySource = s.DiscoverySource,
        DiscoveredAt = s.DiscoveredAt, ProcessedAt = s.CompletedAt, ErrorMessage = s.ErrorMessage
    };

    public Task<PagedResult<SitemapAuditRow>> ListAuditsAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, SitemapListFilter filter, int offset, int take,
        CancellationToken ct = default)
    {
        var all = Audits.Select(a => ToRow(a.Key, a.Value.Id, a.Value.Save))
            .Where(r => filter.Status is null || filter.Status == "All" || r.ValidationStatus == filter.Status).OrderBy(r => r.SitemapUrl).ToList();
        return Task.FromResult(new PagedResult<SitemapAuditRow>(all.Skip(offset).Take(take).ToList(), offset / Math.Max(1, take) + 1, take, all.Count));
    }

    public Task<SitemapAuditRow?> GetAuditAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, Guid sitemapId, CancellationToken ct = default)
    {
        var match = Audits.FirstOrDefault(a => a.Value.Id == sitemapId);
        return Task.FromResult<SitemapAuditRow?>(organizationId != _org || match.Key is null ? null : ToRow(match.Key, match.Value.Id, match.Value.Save));
    }

    /// <summary>Design gap 7: stored sources by sitemap file id.</summary>
    public readonly Dictionary<Guid, (Guid Org, Guid Site, SitemapSourceRow Row)> Sources = new();

    public Task SaveSourceAsync(Guid organizationId, Guid websiteId, Guid sitemapAuditId, string content, bool truncated, DateTimeOffset now, CancellationToken ct = default)
    {
        Sources[sitemapAuditId] = (organizationId, websiteId, new SitemapSourceRow { Content = content, StoredChars = content.Length, Truncated = truncated });
        return Task.CompletedTask;
    }

    public Task<SitemapSourceRow?> GetSourceAsync(Guid organizationId, Guid websiteId, Guid sitemapAuditId, CancellationToken ct = default) =>
        Task.FromResult(Sources.TryGetValue(sitemapAuditId, out var s) && s.Org == organizationId && s.Site == websiteId ? s.Row : null);

    public Task<PagedResult<SitemapUrlRow>> ListUrlsAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, Guid sitemapId, SitemapUrlFilter filter, int offset, int take,
        CancellationToken ct = default)
    {
        var all = Urls.Where(u => u.Key.Item1 == sitemapId).Select(u => u.Value)
            .Where(u => filter.Status is null || filter.Status == "All" || u.ValidationStatus == filter.Status)
            .OrderBy(u => u.Url, StringComparer.Ordinal)
            .Select(u => new SitemapUrlRow
            {
                Id = Guid.NewGuid(), SitemapId = sitemapId, Url = u.Url, NormalizedUrl = u.NormalizedUrl, ValidationStatus = u.ValidationStatus,
                IndexabilityStatus = u.IsIndexable is null ? "Unknown" : u.IsIndexable == true ? "Indexable" : "Noindex", CanonicalMatchStatus = u.CanonicalMatch,
                CrawlStatusCode = u.CrawlStatusCode, IsFoundInCrawl = u.IsFoundInCrawl, IssueCount = u.IssueCount
            }).ToList();
        return Task.FromResult(new PagedResult<SitemapUrlRow>(all.Skip(offset).Take(take).ToList(), offset / Math.Max(1, take) + 1, take, all.Count));
    }
}

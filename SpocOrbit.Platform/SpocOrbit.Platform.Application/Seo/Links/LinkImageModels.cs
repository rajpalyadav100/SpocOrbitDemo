using SpocOrbit.Platform.Application.Configuration;
using SpocOrbit.Platform.Application.Crawling;
using SpocOrbit.Platform.Domain.Crawling;
using SpocOrbit.Platform.Domain.Enum;

namespace SpocOrbit.Platform.Application.Seo.Links;

// DG-ON-007: pure, I/O-free inputs and contracts of the link and image rule engine. These types deliberately implement neither the crawl-time IRule,
// ITechnicalRule, IMetadataRule nor IContentRule (each interface is auto-registered by its own assembly scan).

/// <summary>Persisted values of seo_page_links.link_type.</summary>
public static class LinkTypes
{
    public const int Internal = 1;
    public const int External = 2;
}

/// <summary>Persisted values of seo_page_links.check_status. Only "Checked" results can make a link broken; "Failed" is a validation failure
/// (timeout, network, rate limited) and is never reported as a confirmed broken link.</summary>
public static class LinkCheckStatuses
{
    public const int NotChecked = 0;
    public const int Checked = 1;
    public const int Skipped = 2;
    public const int Failed = 3;
}

/// <summary>Persisted values of seo_page_images.image_status. "Failed" and "Skipped" are validation outcomes, separate from a confirmed "Broken" image.</summary>
public static class ImageCheckStatuses
{
    public const int NotChecked = 0;
    public const int Available = 1;
    public const int Broken = 2;
    public const int Skipped = 3;
    public const int Failed = 4;
}

/// <summary>One crawled URL of the audit with the facts the link rules need (Dapper row and rule input).</summary>
public sealed class LinkPage
{
    public Guid CrawlPageId { get; set; }
    public string Url { get; set; } = string.Empty;
    public string? FinalUrl { get; set; }
    public int CrawlStatus { get; set; }
    public int? StatusCode { get; set; }
    public string? DiscoverySource { get; set; }
    public string? RedirectChainJson { get; set; }
    public DateTimeOffset? FetchedAt { get; set; }
    public int? ExtractionStatus { get; set; }
    public string? CanonicalUrl { get; set; }
}

/// <summary>One extracted link occurrence (Dapper row and rule input). <see cref="SourceUrl"/> is the referring page.</summary>
public sealed class LinkRecord
{
    public Guid Id { get; set; }
    public Guid SourcePageId { get; set; }
    public string SourceUrl { get; set; } = string.Empty;
    public string TargetUrl { get; set; } = string.Empty;
    public string? NormalizedTarget { get; set; }
    public Guid? TargetPageId { get; set; }
    public int LinkType { get; set; }
    public string? Anchor { get; set; }
    public bool Nofollow { get; set; }
    public int CheckStatus { get; set; }
    public int? HttpStatus { get; set; }
    public string? FinalUrl { get; set; }
    public int? Hops { get; set; }
    public bool? IsBroken { get; set; }
}

/// <summary>One extracted image occurrence (Dapper row and rule input). <see cref="PageUrl"/> is the referring page.</summary>
public sealed class ImageRecord
{
    public Guid Id { get; set; }
    public Guid PageId { get; set; }
    public string PageUrl { get; set; } = string.Empty;
    public string ImageUrl { get; set; } = string.Empty;
    public string? AltText { get; set; }
    public bool IsDecorativeCandidate { get; set; }
    public int? WidthAttribute { get; set; }
    public int? HeightAttribute { get; set; }
    public int? NaturalWidth { get; set; }
    public int? NaturalHeight { get; set; }
    public long? FileSizeBytes { get; set; }
    public string? ContentType { get; set; }
    public int Status { get; set; }
    public int? HttpStatus { get; set; }
}

/// <summary>Everything one evaluation needs. Built once per audit; rules read it and never mutate it.</summary>
public sealed class LinkImageAuditContext
{
    private readonly Dictionary<Guid, int> _incoming;

    public LinkImageAuditContext(IReadOnlyList<LinkPage> pages, IReadOnlyList<LinkRecord> links, IReadOnlyList<ImageRecord> images,
        LinksImagesOptions options, DateTimeOffset now)
    {
        Pages = pages;
        Links = links;
        Images = images;
        Options = options;
        Now = now;
        PageById = pages.GroupBy(p => p.CrawlPageId).ToDictionary(g => g.Key, g => g.First());
        InternalLinks = links.Where(l => l.LinkType == LinkTypes.Internal).ToList();

        // Incoming = distinct other pages that link to the page (a self link or repeated links from one page count once).
        var sources = new Dictionary<Guid, HashSet<Guid>>();
        foreach (var l in InternalLinks)
        {
            if (l.TargetPageId is not { } target || target == l.SourcePageId) continue;
            if (!sources.TryGetValue(target, out var set)) sources[target] = set = new HashSet<Guid>();
            set.Add(l.SourcePageId);
        }
        _incoming = sources.ToDictionary(kv => kv.Key, kv => kv.Value.Count);
        Evaluable = pages.Where(IsEvaluable).ToList();
    }

    public IReadOnlyList<LinkPage> Pages { get; }
    public IReadOnlyList<LinkRecord> Links { get; }
    public IReadOnlyList<LinkRecord> InternalLinks { get; }
    public IReadOnlyList<ImageRecord> Images { get; }
    public LinksImagesOptions Options { get; }
    public DateTimeOffset Now { get; }
    public IReadOnlyDictionary<Guid, LinkPage> PageById { get; }

    /// <summary>Pages that were fetched successfully (2xx, not a redirect source): the only pages orphan and low-link rules evaluate.</summary>
    public IReadOnlyList<LinkPage> Evaluable { get; }

    /// <summary>False when no link was extracted at all; orphan rules then produce nothing instead of calling every page orphaned.</summary>
    public bool LinkDataAvailable => Links.Count > 0;

    public int PagesDiscovered => Pages.Count;
    public int PagesCrawled => Pages.Count(p => p.CrawlStatus == (int)CrawlPageStatus.Fetched);
    public int PagesExtracted => Pages.Count(p => p.ExtractionStatus == (int)ExtractionStatus.Completed);

    /// <summary>Share (0-100) of discovered pages whose links were extracted.</summary>
    public double CoveragePercent => PagesDiscovered == 0 ? 0 : Math.Round(100.0 * PagesExtracted / PagesDiscovered, 1);

    public int IncomingCount(Guid pageId) => _incoming.GetValueOrDefault(pageId);

    public static bool IsHomepage(LinkPage p) => string.Equals(p.DiscoverySource, CrawlDiscoverySource.Homepage, StringComparison.OrdinalIgnoreCase);

    public static bool IsEvaluable(LinkPage p) =>
        p.CrawlStatus == (int)CrawlPageStatus.Fetched && p.StatusCode is >= 200 and < 300 && !IsRedirectSource(p);

    private static bool IsRedirectSource(LinkPage p) =>
        !string.IsNullOrWhiteSpace(p.FinalUrl) && !string.Equals(UrlNormalizer.Normalize(p.FinalUrl), UrlNormalizer.Normalize(p.Url), StringComparison.Ordinal);
}

/// <summary>A rule hit. <see cref="Url"/> is the affected (referring) page; <see cref="Key"/> separates several hits on one page (target or image URL).</summary>
public sealed record LinkImageFinding(Guid CrawlPageId, string Url, string Evidence, string Key, string? TargetUrl = null, int? HttpStatus = null,
    string? FinalUrl = null, int? Hops = null, string? ImageUrl = null);

/// <summary>Static, versioned rule definition. <see cref="IssueKind"/> is "Link" or "Image"; <see cref="Category"/> the display category.</summary>
public sealed record LinkImageRuleDefinition(string RuleCode, string RuleName, string IssueKind, string Category, SeoCategory SeoCategory, SeoSeverity Severity,
    string RuleVersion, string Description, string Recommendation);

/// <summary>A pure rule over an audit. Implementations are registered by <c>ILinkImageRule</c> assembly scan.</summary>
public interface ILinkImageRule
{
    /// <summary>Stable code LINK-001..LINK-006 or IMG-001..IMG-004.</summary>
    string RuleCode { get; }

    IEnumerable<LinkImageFinding> Evaluate(LinkImageAuditContext audit);
}

/// <summary>Outcome of one rule: its findings, or <see cref="Failed"/> when the rule threw (logged; never aborts the run).</summary>
public sealed record LinkImageRuleOutcome(LinkImageRuleDefinition Rule, IReadOnlyList<LinkImageFinding> Findings, bool Failed);

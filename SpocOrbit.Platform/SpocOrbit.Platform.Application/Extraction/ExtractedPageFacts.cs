using SpocOrbit.Platform.Domain.Enum;

namespace SpocOrbit.Platform.Application.Extraction;

/// <summary>
/// DG-ON-003: the normalized, persisted result of extracting one page. Collections are stored as JSON text
/// (<c>[]</c>/<c>{}</c> when the element is absent). Raw HTML is never part of this model.
/// </summary>
public sealed record ExtractedPageFacts(
    ExtractionStatus Status,
    string Version,
    string? ContentHash = null,
    string? PageTitle = null,
    string? MetaDescription = null,
    string? CanonicalUrl = null,
    string? RobotsMeta = null,
    string? XRobotsTag = null,
    string? Language = null,
    string? Viewport = null,
    int? WordCount = null,
    string? HeadingsJson = null,
    string? ImagesJson = null,
    string? LinksJson = null,
    string? StructuredDataJson = null,
    string? OpenGraphJson = null,
    string? SocialMetadataJson = null,
    string? HreflangJson = null,
    string? ResponseHeadersJson = null,
    string? ErrorCode = null,
    string? ErrorMessage = null,
    string? MainContentText = null, // DG-ON-006: normalized main content (nav/header/footer/aside stripped), one block per line; never raw HTML
    string? InsecureResourcesJson = null); // GAP-08: http:// URLs of actively loaded resources (src / stylesheet, preload, icon link), capped

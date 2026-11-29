using SpocOrbit.Platform.Application.Models.Seo;

namespace SpocOrbit.Platform.Application.Ports.In;

/// <summary>Runs the SEO rules for a crawled page and persists the resulting findings.</summary>
public interface ISeoScanner
{
    Task ScanPageAsync(Guid organizationId, Guid websiteId, Guid? crawlJobId, SeoPageContext page, CancellationToken ct = default);

    /// <summary>Site-level checks that aren't tied to a single crawled page (e.g. sitemap.xml presence).</summary>
    Task ScanSiteAsync(Guid organizationId, Guid websiteId, Guid? crawlJobId, Uri root, CancellationToken ct = default);
}

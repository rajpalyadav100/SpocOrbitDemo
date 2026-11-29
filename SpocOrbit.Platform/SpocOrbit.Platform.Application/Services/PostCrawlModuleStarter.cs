using Microsoft.Extensions.Logging;
using SpocOrbit.Platform.Application.Configuration;
using SpocOrbit.Platform.Application.Models.Crawl;
using SpocOrbit.Platform.Application.Models.Performance;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Application.Ports.Out;
using SpocOrbit.Platform.Domain.Constants;
using SpocOrbit.Platform.Domain.Exceptions;

namespace SpocOrbit.Platform.Application.Services;

/// <summary>
/// DG-ON-XXX: starts each On-Page module through the same service method its "Run" button uses, so every module keeps its own rules
/// (completed audit, extracted page facts, plan limits, idempotent queueing, settings). A module that declines with a domain exception
/// (e.g. "no extracted page facts", plan limit, disabled in settings) is reported as Skipped with its message.
/// </summary>
public sealed class PostCrawlModuleStarter : IPostCrawlModuleStarter
{
    /// <summary>
    /// Actor recorded on rows a module writes for an automatic run (e.g. recommendations' created_by, a performance audit's
    /// requested_by). These columns are nullable and not linked to users; an empty id means "system".
    /// </summary>
    public static readonly Guid SystemActor = Guid.Empty;

    private readonly ITechnicalSeoService _technical;
    private readonly IMetadataAnalysisService _metadata;
    private readonly IContentAnalysisService _content;
    private readonly ILinksImagesService _linksImages;
    private readonly ISitemapAuditService _sitemaps;
    private readonly IStructuredDataService _structuredData;
    private readonly IPerformanceService _performance;
    private readonly IRecommendationService _recommendations;
    private readonly ICrawlConfigurationRepository _configs;
    private readonly ICrawlSettingsRepository _crawlSettings;
    private readonly PerformanceOptions _performanceOptions;
    private readonly ILogger<PostCrawlModuleStarter> _logger;

    public PostCrawlModuleStarter(ITechnicalSeoService technical, IMetadataAnalysisService metadata, IContentAnalysisService content,
        ILinksImagesService linksImages, ISitemapAuditService sitemaps, IStructuredDataService structuredData, IPerformanceService performance,
        IRecommendationService recommendations, ICrawlConfigurationRepository configs, ICrawlSettingsRepository crawlSettings,
        PerformanceOptions performanceOptions, ILogger<PostCrawlModuleStarter> logger)
    {
        _configs = configs;
        _crawlSettings = crawlSettings;
        _performanceOptions = performanceOptions;
        _technical = technical;
        _metadata = metadata;
        _content = content;
        _linksImages = linksImages;
        _sitemaps = sitemaps;
        _structuredData = structuredData;
        _performance = performance;
        _recommendations = recommendations;
        _logger = logger;
    }

    public async Task<PostCrawlModuleOutcome> StartAsync(string module, PostCrawlTarget t, CancellationToken ct = default)
    {
        try
        {
            switch (module)
            {
                case PostCrawlModules.TechnicalSeo:
                    await _technical.EvaluateAsync(t.OrganizationId, t.WebsiteId, t.CrawlJobId, null, false, ct);
                    break;
                case PostCrawlModules.Metadata:
                    await _metadata.RunAsync(t.OrganizationId, t.WebsiteId, t.CrawlJobId, ct);
                    break;
                case PostCrawlModules.ContentQuality:
                    await _content.RunAsync(t.OrganizationId, t.WebsiteId, t.CrawlJobId, ct);
                    break;
                case PostCrawlModules.LinksImages:
                    await _linksImages.RunAsync(t.OrganizationId, t.WebsiteId, t.CrawlJobId, ct);
                    break;
                case PostCrawlModules.Sitemaps:
                    await _sitemaps.RunAsync(t.OrganizationId, t.WebsiteId, t.CrawlJobId, ct);
                    break;
                case PostCrawlModules.StructuredData:
                    await _structuredData.RunAsync(t.OrganizationId, t.WebsiteId, t.CrawlJobId, ct);
                    break;
                case PostCrawlModules.PagePerformance:
                    var pageIds = await ChangedPagesAsync(t, ct);
                    if (pageIds is { Count: 0 })
                    {
                        return new PostCrawlModuleOutcome(module, PostCrawlModuleOutcome.Skipped, "No pages changed since the previous crawl.");
                    }
                    await _performance.StartAsync(t.OrganizationId, SystemActor, t.WebsiteId, new PerformanceStartInput(t.CrawlJobId, pageIds, null), ct);
                    break;
                case PostCrawlModules.Recommendations:
                    await _recommendations.GenerateRulesAsync(t.OrganizationId, SystemActor, t.WebsiteId, t.CrawlJobId, ct: ct);
                    break;
                default:
                    return new PostCrawlModuleOutcome(module, PostCrawlModuleOutcome.Skipped, "Unknown analysis.");
            }
            return new PostCrawlModuleOutcome(module, PostCrawlModuleOutcome.Started, null);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (DomainException ex)
        {
            // The module's own rule declined (same message the Run button would show); not an error of the automation.
            _logger.LogInformation("Post-crawl {Module} skipped for crawl job {CrawlJobId}: {Reason}", module, t.CrawlJobId, ex.Message);
            return new PostCrawlModuleOutcome(module, PostCrawlModuleOutcome.Skipped, Truncate(ex.Message));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Post-crawl {Module} failed to start for crawl job {CrawlJobId}", module, t.CrawlJobId);
            return new PostCrawlModuleOutcome(module, PostCrawlModuleOutcome.Failed, "The analysis could not be started.");
        }
    }

    /// <summary>
    /// DG-ON-017 "Skip unchanged pages": when the website enabled it, Page Performance measures only pages that are new or whose content
    /// hash changed since the previous completed crawl. Null = setting off (measure the crawl's pages as before). Crawl-time SEO rules
    /// still run on every page, so issue history stays complete.
    /// </summary>
    private async Task<IReadOnlyList<Guid>?> ChangedPagesAsync(PostCrawlTarget t, CancellationToken ct)
    {
        var config = await _configs.GetByWebsiteAsync(t.OrganizationId, t.WebsiteId, ct);
        if (config is not { SkipUnchangedPages: true })
        {
            return null;
        }
        return await _crawlSettings.ListChangedPageIdsAsync(t.OrganizationId, t.WebsiteId, t.CrawlJobId,
            Math.Max(1, _performanceOptions.MaxPagesPerAudit), ct);
    }

    private static string Truncate(string s) => s.Length <= 300 ? s : s[..300];
}

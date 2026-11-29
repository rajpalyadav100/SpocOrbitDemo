using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.Performance;

namespace SpocOrbit.Platform.Application.Ports.In;

/// <summary>
/// DG-ON-012: page performance and Core Web Vitals. Every call first proves the website belongs to the organization (404 otherwise); pages, audits and recommendations are
/// reached only through that website. An audit measures crawled pages on Mobile and/or Desktop through the performance provider (Lab and Field kept apart, missing metrics
/// stay unavailable, never 0), stores metric history, derives issues and rule-based recommendations, and optionally explains a recommendation with the AI client.
/// </summary>
public interface IPerformanceService
{
    /// <summary>Queues a performance audit of the website's eligible pages (or the selected pages). Idempotent while one is queued or running. 409 when the provider is not configured, the website has no completed crawl or no eligible page; 402 when the plan limit is reached.</summary>
    Task<PerformanceAuditDto> StartAsync(Guid organizationId, Guid userId, Guid websiteId, PerformanceStartInput input, CancellationToken ct = default);

    /// <summary>Queues an audit of one page (Analyze selected page).</summary>
    Task<PerformanceAuditDto> AnalyzePageAsync(Guid organizationId, Guid userId, Guid websiteId, Guid pageId, IReadOnlyList<string>? devices, CancellationToken ct = default);

    /// <summary>Worker entry point: claims and executes one queued audit. Returns 1 when an audit was handled, otherwise 0. Never throws for an audit's failure.</summary>
    Task<int> ProcessPendingAsync(TimeSpan lease, CancellationToken ct = default);

    /// <summary>The website's performance audits, newest first (for the audit run selector).</summary>
    Task<IReadOnlyList<PerformanceAuditDto>> ListAuditsAsync(Guid organizationId, Guid websiteId, CancellationToken ct = default);

    Task<PerformanceAuditDto> GetAuditAsync(Guid organizationId, Guid websiteId, Guid auditId, CancellationToken ct = default);

    Task<PerformanceOverviewDto> GetOverviewAsync(Guid organizationId, Guid websiteId, Guid? auditId, CancellationToken ct = default);

    /// <summary>Core Web Vitals screen: LCP, INP and CLS cards and trends (one line per device, Lab/Field and provider). Lab and Field are never merged; a vital with no measurement is an unavailable card, never 0. 404 for another organization's website, audit or page.</summary>
    Task<PerformanceCwvDto> GetCoreWebVitalsAsync(Guid organizationId, Guid websiteId, PerformanceCwvFilter filter, CancellationToken ct = default);

    Task<PagedResult<PerformancePageListItemDto>> ListPagesAsync(Guid organizationId, Guid websiteId, PerformancePageFilter filter, int page, int pageSize, CancellationToken ct = default);

    Task<PerformancePageDetailDto> GetPageAsync(Guid organizationId, Guid websiteId, Guid pageId, Guid? auditId, CancellationToken ct = default);

    Task<PagedResult<PerformanceMetricDto>> ListPageMetricsAsync(Guid organizationId, Guid websiteId, Guid pageId, PerformanceMetricFilter filter, int page, int pageSize, CancellationToken ct = default);

    Task<PagedResult<PerformanceIssueDto>> ListPageIssuesAsync(Guid organizationId, Guid websiteId, Guid pageId, Guid? auditId, int page, int pageSize, CancellationToken ct = default);

    Task<PagedResult<PerformanceRecommendationDto>> ListRecommendationsAsync(Guid organizationId, Guid websiteId, PerformanceRecommendationFilter filter, int page, int pageSize, CancellationToken ct = default);

    Task<PerformanceRecommendationDto> GetRecommendationAsync(Guid organizationId, Guid websiteId, Guid recommendationId, CancellationToken ct = default);

    /// <summary>Creates rule-based recommendations from an audit's issues (optionally one page). Idempotent per audit, page and rule.</summary>
    Task<PerformanceGenerateResultDto> GenerateRecommendationsAsync(Guid organizationId, Guid websiteId, Guid auditId, Guid? pageId, CancellationToken ct = default);

    /// <summary>AI explanation of a recommendation (an AI suggestion, never applied to the website). Metered with the monthly AI credits; a stored explanation is returned without a new charge.</summary>
    Task<PerformanceExplainDto> ExplainRecommendationAsync(Guid organizationId, Guid userId, Guid websiteId, Guid recommendationId, CancellationToken ct = default);
}

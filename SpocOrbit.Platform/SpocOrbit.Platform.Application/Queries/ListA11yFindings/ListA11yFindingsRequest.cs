using SpocOrbit.Platform.Application.Models.Accessibility;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Domain.Enum;
using MediatR;

namespace SpocOrbit.Platform.Application.Queries.ListA11yFindings;

/// <summary>Lists accessibility findings (DG-A11Y-001). BE-A11Y-001 adds paging, sorting and the review-type /
/// rule / URL / WCAG filters; every new member is optional so existing callers are unaffected.</summary>
public class ListA11yFindingsRequest : IRequest<ApiResponse<A11yFindingsResponse>>
{
    public Guid WebsiteId { get; set; }
    public A11ySeverity? Severity { get; set; }
    public FindingStatus? Status { get; set; }
    public bool? NeedsManualReview { get; set; }
    /// <summary>Defaults to the latest completed crawl job.</summary>
    public Guid? CrawlJobId { get; set; }
    /// <summary><c>Automated</c> or <c>NeedsReview</c>.</summary>
    public string? ReviewType { get; set; }
    public string? RuleCode { get; set; }
    /// <summary>Case-insensitive "contains" on the page URL (2-200 chars).</summary>
    public string? Url { get; set; }
    /// <summary><c>A</c>, <c>AA</c>, <c>AAA</c> or <c>BestPractice</c>.</summary>
    public string? WcagLevel { get; set; }
    public string? Principle { get; set; }
    /// <summary>Comma-separated; prefix a key with <c>-</c> for descending. Keys: severity, url, elementCount, ruleCode, detectedAt.</summary>
    public string? Sort { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 25;
}

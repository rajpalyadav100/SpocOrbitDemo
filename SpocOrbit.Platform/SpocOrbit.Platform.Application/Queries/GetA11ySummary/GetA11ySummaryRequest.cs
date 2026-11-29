using SpocOrbit.Platform.Application.Models.Accessibility;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using MediatR;

namespace SpocOrbit.Platform.Application.Queries.GetA11ySummary;

/// <summary>BE-A11Y-001 API 1: counts of automated issues / items needing review for the latest completed
/// crawl (or <see cref="CrawlJobId"/>). Always carries the disclaimer; never a score or pass/fail flag.</summary>
public class GetA11ySummaryRequest : IRequest<ApiResponse<AccessibilitySummaryDto>>
{
    public Guid WebsiteId { get; set; }
    public Guid? CrawlJobId { get; set; }
}

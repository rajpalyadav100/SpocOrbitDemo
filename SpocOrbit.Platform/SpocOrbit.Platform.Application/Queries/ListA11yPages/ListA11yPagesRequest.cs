using SpocOrbit.Platform.Application.Models.Accessibility;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using MediatR;

namespace SpocOrbit.Platform.Application.Queries.ListA11yPages;

/// <summary>BE-A11Y-001 API 5: per-page scan status, duration, counts and error code for a crawl job.</summary>
public class ListA11yPagesRequest : IRequest<ApiResponse<A11yScannedPagesResponse>>
{
    public Guid WebsiteId { get; set; }
    public Guid? CrawlJobId { get; set; }
    public string? Status { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 25;
}

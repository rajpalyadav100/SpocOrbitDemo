using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.PageFacts;
using MediatR;

namespace SpocOrbit.Platform.Application.Queries.GetPageFacts;

/// <summary>DG-ON-003 API 5: complete normalized facts of one crawled page.</summary>
public class GetPageFactsRequest : IRequest<ApiResponse<PageFactDetailDto>>
{
    public Guid WebsiteId { get; set; }
    public Guid AuditId { get; set; }
    public Guid CrawlPageId { get; set; }
}

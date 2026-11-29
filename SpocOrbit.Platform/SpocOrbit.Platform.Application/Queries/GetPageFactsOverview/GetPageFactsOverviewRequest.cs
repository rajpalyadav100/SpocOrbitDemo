using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.PageFacts;
using MediatR;

namespace SpocOrbit.Platform.Application.Queries.GetPageFactsOverview;

/// <summary>DG-ON-003 API 3: element coverage across the audit's extracted pages.</summary>
public class GetPageFactsOverviewRequest : IRequest<ApiResponse<PageFactsOverviewDto>>
{
    public Guid WebsiteId { get; set; }
    public Guid AuditId { get; set; }
}

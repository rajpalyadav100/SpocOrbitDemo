using MediatR;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Recommendations;

namespace SpocOrbit.Platform.Application.Queries.GetRecommendationOverview;

/// <summary>BE-ON-011: Overview tab. KPIs, type and priority distribution, key insights and (when the organization shows it) the AI usage summary, all tenant and website scoped.</summary>
public class GetRecommendationOverviewRequest : IRequest<ApiResponse<RecommendationOverviewDto>>
{
    public Guid WebsiteId { get; set; }
    public Guid? AuditId { get; set; }
}

using MediatR;
using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Cms;

namespace SpocOrbit.Platform.Application.Queries.ListCmsEligibleRecommendations;

/// <summary>BE-ON-015.4: lists approved recommendations the connected CMS provider can apply.</summary>
public class ListCmsEligibleRecommendationsRequest : IRequest<ApiResponse<IReadOnlyList<CmsEligibleRecommendationDto>>>
{
    public Guid WebsiteId { get; set; }
    public Guid ConnectionId { get; set; }
}

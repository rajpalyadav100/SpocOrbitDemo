using MediatR;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Metadata;

namespace SpocOrbit.Platform.Application.Queries.ListMetadataRecommendations;

/// <summary>DG-ON-005: recommendations of an audit's open metadata and heading issues, grouped by issue type, with affected-page counts.</summary>
public class ListMetadataRecommendationsRequest : IRequest<ApiResponse<IReadOnlyList<MetadataRecommendationDto>>>
{
    public Guid WebsiteId { get; set; }
    public Guid AuditId { get; set; }
}

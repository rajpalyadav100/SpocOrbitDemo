using MediatR;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Recommendations;

namespace SpocOrbit.Platform.Application.Queries.GetRecommendationSettings;

/// <summary>BE-ON-011.10: the organization's recommendation preferences (defaults when none are saved). Never contains provider secrets; canEdit reflects the caller's role.</summary>
public class GetRecommendationSettingsRequest : IRequest<ApiResponse<RecSettingsDto>>
{
    public Guid WebsiteId { get; set; }
}

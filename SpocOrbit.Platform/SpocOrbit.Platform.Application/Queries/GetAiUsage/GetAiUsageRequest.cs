using MediatR;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Recommendations;

namespace SpocOrbit.Platform.Application.Queries.GetAiUsage;

/// <summary>BE-ON-011.9: plan, credits (total, used, remaining, percent), reset date and usage by feature for the caller's organization.</summary>
public class GetAiUsageRequest : IRequest<ApiResponse<AiUsageDetailDto>>
{
    public Guid WebsiteId { get; set; }
}

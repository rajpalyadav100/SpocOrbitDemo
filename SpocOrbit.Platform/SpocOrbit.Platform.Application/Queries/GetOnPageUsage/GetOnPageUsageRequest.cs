using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Billing;
using MediatR;

namespace SpocOrbit.Platform.Application.Queries.GetOnPageUsage;

/// <summary>GAP-14: On-Page usage and remaining quota for the caller's active organization (no inputs; tenant from the JWT).</summary>
public class GetOnPageUsageRequest : IRequest<ApiResponse<OnPageUsageSnapshot>>
{
}

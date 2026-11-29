using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Billing;
using MediatR;

namespace SpocOrbit.Platform.Application.Queries.GetUsage;

/// <summary>Current usage and remaining quota for the caller's active organization.</summary>
public class GetUsageRequest : IRequest<ApiResponse<UsageSnapshot>>
{
}

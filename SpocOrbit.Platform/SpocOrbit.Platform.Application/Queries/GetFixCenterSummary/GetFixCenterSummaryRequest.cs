using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Fixes;
using MediatR;

namespace SpocOrbit.Platform.Application.Queries.GetFixCenterSummary;

/// <summary>BE-FIX-001: counts over the organization's current problems that have a suggested fix.</summary>
public class GetFixCenterSummaryRequest : IRequest<ApiResponse<FixCenterSummaryDto>>
{
    public Guid? WebsiteId { get; set; }
}

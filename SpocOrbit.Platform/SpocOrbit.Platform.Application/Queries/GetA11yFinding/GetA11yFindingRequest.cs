using SpocOrbit.Platform.Application.Models.Accessibility;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using MediatR;

namespace SpocOrbit.Platform.Application.Queries.GetA11yFinding;

/// <summary>BE-A11Y-001 API 3: one finding with its affected elements, rule, WCAG references and disclaimer.</summary>
public class GetA11yFindingRequest : IRequest<ApiResponse<A11yFindingDetailDto>>
{
    public Guid WebsiteId { get; set; }
    public Guid FindingId { get; set; }
}

using SpocOrbit.Platform.Application.Models.Accessibility;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Domain.Enum;
using MediatR;

namespace SpocOrbit.Platform.Application.Commands.UpdateA11yFindingStatus;

/// <summary>User acted on a finding: marks it Resolved (fixed) or Ignored (won't-fix/false positive).</summary>
public class UpdateA11yFindingStatusRequest : IRequest<ApiResponse<A11yFindingDto>>
{
    public Guid WebsiteId { get; set; }
    public Guid FindingId { get; set; }
    public FindingStatus Status { get; set; }
}

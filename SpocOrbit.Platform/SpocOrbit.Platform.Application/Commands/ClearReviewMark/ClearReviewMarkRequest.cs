using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Domain.Enum;
using MediatR;

namespace SpocOrbit.Platform.Application.Commands.ClearReviewMark;

/// <summary>BE-FIX-001: clears the active review mark. Allowed for the person who marked it, the assignee, an Admin or an
/// Owner; needs the mark's current ETag in <c>If-Match</c>.</summary>
public class ClearReviewMarkRequest : IRequest<ApiResponse<bool>>
{
    public ProblemSource Source { get; set; }
    public Guid FindingId { get; set; }
    public string? IfMatch { get; set; }
}

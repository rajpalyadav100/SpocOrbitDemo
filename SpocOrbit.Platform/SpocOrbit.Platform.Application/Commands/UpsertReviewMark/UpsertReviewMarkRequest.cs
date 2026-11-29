using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Fixes;
using SpocOrbit.Platform.Domain.Enum;
using MediatR;

namespace SpocOrbit.Platform.Application.Commands.UpsertReviewMark;

/// <summary>BE-FIX-001: marks a problem's fix for review (or updates the mark's note/assignee). The mark is keyed by the
/// problem's fingerprint, so it survives re-crawls. Updating needs <c>If-Match</c>; an unchanged repeat is idempotent.</summary>
public class UpsertReviewMarkRequest : IRequest<ApiResponse<ReviewMarkResult>>
{
    public ProblemSource Source { get; set; }
    public Guid FindingId { get; set; }
    public string? Note { get; set; }
    public Guid? AssigneeUserId { get; set; }
    public string? IfMatch { get; set; }
}

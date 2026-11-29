using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Fixes;
using SpocOrbit.Platform.Domain.Enum;
using MediatR;

namespace SpocOrbit.Platform.Application.Commands.RecordFixAction;

/// <summary>DG-FIX-001: records a user action against a fix (Copied/MarkedForReview/Dismissed/Viewed).
/// Every call is audit-logged; MarkedForReview and Dismissed also update the fix's review status.</summary>
public class RecordFixActionRequest : IRequest<ApiResponse<FixRecommendationDto>>
{
    public Guid FixId { get; set; }
    public FixAuditAction Action { get; set; }
    public string? Metadata { get; set; }
}

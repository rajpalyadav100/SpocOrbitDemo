using MediatR;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Keywords;

namespace SpocOrbit.Platform.Application.Commands.UpdateCannibalizationStatus;

/// <summary>BE-ON-010.5: moves a candidate through its review lifecycle (Open, InReview, Accepted, Dismissed, Resolved) and/or updates its review notes. Invalid transitions return 409.</summary>
public class UpdateCannibalizationStatusRequest : IRequest<ApiResponse<CannibalizationStatusUpdateDto>>
{
    public Guid WebsiteId { get; set; }
    public Guid CandidateId { get; set; }
    public string? Status { get; set; }
    public string? Notes { get; set; }
}

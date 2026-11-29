using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Seo;
using MediatR;

namespace SpocOrbit.Platform.Application.Commands.UpdateSeoFindingStatus;

/// <summary>User acted on a finding. GAP-18: sets the unified issue status (Open, InReview, Accepted, Ignored, Fixed); Resolved is answered with 409
/// because it only follows a passed verification.</summary>
public class UpdateSeoFindingStatusRequest : IRequest<ApiResponse<SeoFindingDto>>
{
    public Guid WebsiteId { get; set; }
    public Guid FindingId { get; set; }
    public string Status { get; set; } = string.Empty;
}

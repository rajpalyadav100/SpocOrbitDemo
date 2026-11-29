using MediatR;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Recommendations;

namespace SpocOrbit.Platform.Application.Commands.DeleteRecommendation;

/// <summary>BE-ON-011.2: soft-deletes a Pending or Dismissed recommendation. Versions and audit history are retained (no cascade).</summary>
public class DeleteRecommendationRequest : IRequest<ApiResponse<object?>>
{
    public Guid WebsiteId { get; set; }
    public Guid Id { get; set; }
}

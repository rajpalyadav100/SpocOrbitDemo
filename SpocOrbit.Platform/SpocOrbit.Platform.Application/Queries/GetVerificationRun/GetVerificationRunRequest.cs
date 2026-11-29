using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Verification;
using MediatR;

namespace SpocOrbit.Platform.Application.Queries.GetVerificationRun;

/// <summary>BE-FIX-002: one verification run (poll until <c>status</c> is Completed or Expired).</summary>
public class GetVerificationRunRequest : IRequest<ApiResponse<VerificationRunDto>>
{
    public Guid RunId { get; set; }
}

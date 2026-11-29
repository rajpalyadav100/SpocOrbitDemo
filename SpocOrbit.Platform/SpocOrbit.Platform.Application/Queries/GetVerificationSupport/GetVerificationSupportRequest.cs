using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Verification;
using SpocOrbit.Platform.Domain.Enum;
using MediatR;

namespace SpocOrbit.Platform.Application.Queries.GetVerificationSupport;

/// <summary>BE-FIX-002: whether (and how) a problem can be verified right now, so the UI can explain a disabled button.</summary>
public class GetVerificationSupportRequest : IRequest<ApiResponse<VerificationSupportDto>>
{
    public ProblemSource Source { get; set; }
    public Guid FindingId { get; set; }
}

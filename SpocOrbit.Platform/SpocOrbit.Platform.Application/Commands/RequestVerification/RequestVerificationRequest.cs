using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Verification;
using SpocOrbit.Platform.Domain.Enum;
using MediatR;

namespace SpocOrbit.Platform.Application.Commands.RequestVerification;

/// <summary>BE-FIX-002: asks for an asynchronous re-check of a problem. <see cref="IdempotencyKey"/> comes from the
/// <c>Idempotency-Key</c> header (required; a missing key is answered with 428 by the service).</summary>
public class RequestVerificationRequest : IRequest<ApiResponse<VerificationRequestResultDto>>
{
    public ProblemSource Source { get; set; }
    public Guid FindingId { get; set; }
    public string? IdempotencyKey { get; set; }
}

using SpocOrbit.Platform.Application.Models.Auth;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using MediatR;

namespace SpocOrbit.Platform.Application.Commands.VerifyEmail;

/// <summary>AUTH-002: consumes an email verification token from the emailed link. Anonymous; the account comes from the token only.</summary>
public class VerifyEmailRequest : IRequest<ApiResponse<EmailVerificationResult>>
{
    public string Token { get; set; } = string.Empty;
}

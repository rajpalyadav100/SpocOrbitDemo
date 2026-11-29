using SpocOrbit.Platform.Application.Models.Auth;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Ports.In;
using MediatR;

namespace SpocOrbit.Platform.Application.Commands.VerifyEmail;

/// <summary>AUTH-002: anonymous use case; returns only the verification status, never user details or token data.</summary>
public class VerifyEmailHandler : IRequestHandler<VerifyEmailRequest, ApiResponse<EmailVerificationResult>>
{
    private readonly IServiceContainer _serviceContainer;

    public VerifyEmailHandler(IServiceContainer serviceContainer) => _serviceContainer = serviceContainer;

    public async Task<ApiResponse<EmailVerificationResult>> Handle(VerifyEmailRequest request, CancellationToken cancellationToken)
    {
        var result = await _serviceContainer.AuthService.VerifyEmailAsync(request.Token, cancellationToken).ConfigureAwait(false);
        var message = result.Status == EmailVerificationResult.Verified ? "Email verified." : "Email already verified.";
        return ApiResponse<EmailVerificationResult>.Ok(result, message);
    }
}

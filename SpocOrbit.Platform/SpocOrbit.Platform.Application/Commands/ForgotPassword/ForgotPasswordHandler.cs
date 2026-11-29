using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Ports.In;
using MediatR;

namespace SpocOrbit.Platform.Application.Commands.ForgotPassword;

/// <summary>UTH-001: anonymous use case; never reveals account existence.</summary>
public class ForgotPasswordHandler : IRequestHandler<ForgotPasswordRequest, ApiResponse<object?>>
{
    /// <summary>The single public message returned for every accepted request.</summary>
    public const string GenericMessage = "If an account exists for this email, a password reset link has been sent.";

    private readonly IServiceContainer _serviceContainer;

    public ForgotPasswordHandler(IServiceContainer serviceContainer) => _serviceContainer = serviceContainer;

    public async Task<ApiResponse<object?>> Handle(ForgotPasswordRequest request, CancellationToken cancellationToken)
    {
        await _serviceContainer.AuthService.ForgotPasswordAsync(request.Email, cancellationToken).ConfigureAwait(false);
        return ApiResponse<object?>.Ok(null, GenericMessage);
    }
}

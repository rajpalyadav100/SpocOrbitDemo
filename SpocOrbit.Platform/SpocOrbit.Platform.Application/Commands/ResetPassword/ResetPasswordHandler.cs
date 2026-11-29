using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Ports.In;
using MediatR;

namespace SpocOrbit.Platform.Application.Commands.ResetPassword;

/// <summary>UTH-001: anonymous use case; succeeds only after the token is consumed and the password committed.</summary>
public class ResetPasswordHandler : IRequestHandler<ResetPasswordRequest, ApiResponse<object?>>
{
    private readonly IServiceContainer _serviceContainer;

    public ResetPasswordHandler(IServiceContainer serviceContainer) => _serviceContainer = serviceContainer;

    public async Task<ApiResponse<object?>> Handle(ResetPasswordRequest request, CancellationToken cancellationToken)
    {
        await _serviceContainer.AuthService.ResetPasswordAsync(request.Token, request.NewPassword, cancellationToken).ConfigureAwait(false);
        return ApiResponse<object?>.Ok(null, "Your password has been updated. You can now sign in with your new password.");
    }
}

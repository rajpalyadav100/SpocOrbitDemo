using SpocOrbit.Platform.Application.Models.Auth;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Ports.In;
using MediatR;

namespace SpocOrbit.Platform.Application.Queries.ValidateResetToken;

/// <summary>UTH-001: anonymous, read-only. Invalid / expired / used tokens surface as 422 with a machine-readable code.</summary>
public class ValidateResetTokenHandler : IRequestHandler<ValidateResetTokenRequest, ApiResponse<ResetTokenStatus>>
{
    private readonly IServiceContainer _serviceContainer;

    public ValidateResetTokenHandler(IServiceContainer serviceContainer) => _serviceContainer = serviceContainer;

    public async Task<ApiResponse<ResetTokenStatus>> Handle(ValidateResetTokenRequest request, CancellationToken cancellationToken)
    {
        var status = await _serviceContainer.AuthService.ValidateResetTokenAsync(request.Token, cancellationToken).ConfigureAwait(false);
        return ApiResponse<ResetTokenStatus>.Ok(status, "The reset link is valid.");
    }
}

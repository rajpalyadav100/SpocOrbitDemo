using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;
using MediatR;

namespace SpocOrbit.Platform.Application.Commands.ChangePassword;

/// <summary>UTH-001: authenticated use case; existing sessions are kept.</summary>
public class ChangePasswordHandler : IRequestHandler<ChangePasswordRequest, ApiResponse<object?>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public ChangePasswordHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<object?>> Handle(ChangePasswordRequest request, CancellationToken cancellationToken)
    {
        await _serviceContainer.AuthService
            .ChangePasswordAsync(_currentUser.UserId, request.CurrentPassword, request.NewPassword, cancellationToken).ConfigureAwait(false);
        return ApiResponse<object?>.Ok(null, "Your password has been updated.");
    }
}

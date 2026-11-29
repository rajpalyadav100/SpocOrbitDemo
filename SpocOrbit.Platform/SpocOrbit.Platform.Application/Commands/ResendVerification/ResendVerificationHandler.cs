using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Ports.In;
using MediatR;

namespace SpocOrbit.Platform.Application.Commands.ResendVerification;

/// <summary>AUTH-002: anonymous use case; never reveals account existence, verification state or per-account throttling.</summary>
public class ResendVerificationHandler : IRequestHandler<ResendVerificationRequest, ApiResponse<object?>>
{
    /// <summary>The single public message returned for every accepted request.</summary>
    public const string GenericMessage = "If an account needs verification, a new verification link has been sent.";

    private readonly IServiceContainer _serviceContainer;

    public ResendVerificationHandler(IServiceContainer serviceContainer) => _serviceContainer = serviceContainer;

    public async Task<ApiResponse<object?>> Handle(ResendVerificationRequest request, CancellationToken cancellationToken)
    {
        await _serviceContainer.AuthService.ResendVerificationAsync(request.Email, cancellationToken).ConfigureAwait(false);
        return ApiResponse<object?>.Ok(null, GenericMessage);
    }
}

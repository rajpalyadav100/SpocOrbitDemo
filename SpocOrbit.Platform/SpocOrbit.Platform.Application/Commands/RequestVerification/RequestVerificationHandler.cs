using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Verification;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;
using MediatR;

namespace SpocOrbit.Platform.Application.Commands.RequestVerification;

public class RequestVerificationHandler : IRequestHandler<RequestVerificationRequest, ApiResponse<VerificationRequestResultDto>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public RequestVerificationHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<VerificationRequestResultDto>> Handle(RequestVerificationRequest request, CancellationToken cancellationToken)
    {
        var result = await _serviceContainer.VerificationService
            .RequestAsync(_currentUser.OrganizationId, _currentUser.UserId, request.Source, request.FindingId, request.IdempotencyKey, cancellationToken)
            .ConfigureAwait(false);
        var message = result.Replayed ? "Verification already requested with this key."
            : result.AlreadyRunning ? "A verification for this problem is already running."
            : "Verification queued.";
        return ApiResponse<VerificationRequestResultDto>.Ok(result, message);
    }
}

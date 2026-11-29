using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Verification;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;
using MediatR;

namespace SpocOrbit.Platform.Application.Queries.GetVerificationRun;

public class GetVerificationRunHandler : IRequestHandler<GetVerificationRunRequest, ApiResponse<VerificationRunDto>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public GetVerificationRunHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<VerificationRunDto>> Handle(GetVerificationRunRequest request, CancellationToken cancellationToken)
    {
        var result = await _serviceContainer.VerificationService
            .GetRunAsync(_currentUser.OrganizationId, request.RunId, cancellationToken).ConfigureAwait(false);
        return ApiResponse<VerificationRunDto>.Ok(result);
    }
}

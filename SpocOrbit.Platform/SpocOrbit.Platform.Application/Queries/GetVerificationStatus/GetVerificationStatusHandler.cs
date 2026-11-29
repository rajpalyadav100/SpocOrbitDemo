using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Websites;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;
using MediatR;

namespace SpocOrbit.Platform.Application.Queries.GetVerificationStatus;

public class GetVerificationStatusHandler : IRequestHandler<GetVerificationStatusRequest, ApiResponse<VerificationStatusDto>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public GetVerificationStatusHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<VerificationStatusDto>> Handle(GetVerificationStatusRequest request, CancellationToken cancellationToken)
    {
        var status = await _serviceContainer.WebsiteVerificationService
            .GetStatusAsync(_currentUser.OrganizationId, request.WebsiteId, cancellationToken).ConfigureAwait(false);
        return ApiResponse<VerificationStatusDto>.Ok(status);
    }
}

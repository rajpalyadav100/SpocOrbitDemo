using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Websites;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;
using MediatR;

namespace SpocOrbit.Platform.Application.Commands.VerifyWebsite;

public class VerifyWebsiteHandler : IRequestHandler<VerifyWebsiteRequest, ApiResponse<VerificationStatusDto>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public VerifyWebsiteHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<VerificationStatusDto>> Handle(VerifyWebsiteRequest request, CancellationToken cancellationToken)
    {
        var status = await _serviceContainer.WebsiteVerificationService
            .VerifyAsync(_currentUser.OrganizationId, request.WebsiteId, _currentUser.UserId, cancellationToken).ConfigureAwait(false);
        return ApiResponse<VerificationStatusDto>.Ok(status, "Website verified.");
    }
}

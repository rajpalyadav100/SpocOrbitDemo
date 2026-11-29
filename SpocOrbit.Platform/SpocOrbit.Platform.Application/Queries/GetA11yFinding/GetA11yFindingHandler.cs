using SpocOrbit.Platform.Application.Models.Accessibility;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;
using MediatR;

namespace SpocOrbit.Platform.Application.Queries.GetA11yFinding;

public class GetA11yFindingHandler : IRequestHandler<GetA11yFindingRequest, ApiResponse<A11yFindingDetailDto>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public GetA11yFindingHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<A11yFindingDetailDto>> Handle(GetA11yFindingRequest request, CancellationToken cancellationToken)
    {
        var result = await _serviceContainer.AccessibilityService
            .GetFindingAsync(_currentUser.OrganizationId, request.WebsiteId, request.FindingId, cancellationToken)
            .ConfigureAwait(false);
        return ApiResponse<A11yFindingDetailDto>.Ok(result);
    }
}

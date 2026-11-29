using MediatR;
using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Cms;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;

namespace SpocOrbit.Platform.Application.Commands.ValidateCmsChanges;

public class ValidateCmsChangesHandler : IRequestHandler<ValidateCmsChangesRequest, ApiResponse<IReadOnlyList<CmsValidationItemDto>>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public ValidateCmsChangesHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<IReadOnlyList<CmsValidationItemDto>>> Handle(ValidateCmsChangesRequest request, CancellationToken cancellationToken)
    {
        var result = await _serviceContainer.CmsChangeService.ValidateAsync(_currentUser.OrganizationId, new CmsValidateInput(request.WebsiteId, request.ChangeIds), cancellationToken).ConfigureAwait(false);
        return ApiResponse<IReadOnlyList<CmsValidationItemDto>>.Ok(result, "Changes validated.");
    }
}

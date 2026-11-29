using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Crawl;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;
using MediatR;

namespace SpocOrbit.Platform.Application.Commands.SaveOnPageSettings;

/// <summary>DG-ON-017: thin handler; validation, plan checks and persistence live in the settings service.</summary>
public class SaveOnPageSettingsHandler : IRequestHandler<SaveOnPageSettingsRequest, ApiResponse<OnPageSettingsDto>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public SaveOnPageSettingsHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<OnPageSettingsDto>> Handle(SaveOnPageSettingsRequest request, CancellationToken cancellationToken)
    {
        var input = new SaveOnPageSettingsInput(request.Schedule, request.Modules, request.Scope, request.Execution, request.Notifications);
        var settings = await _serviceContainer.OnPageSettingsService
            .SaveAsync(_currentUser.OrganizationId, _currentUser.UserId, request.WebsiteId, input, cancellationToken).ConfigureAwait(false);
        return ApiResponse<OnPageSettingsDto>.Ok(settings, "Crawl settings saved.");
    }
}

using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Crawl;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;
using MediatR;

namespace SpocOrbit.Platform.Application.Queries.GetOnPageSettings;

/// <summary>DG-ON-017: reads the settings for the caller's organization (another tenant's website is a 404).</summary>
public class GetOnPageSettingsHandler : IRequestHandler<GetOnPageSettingsRequest, ApiResponse<OnPageSettingsDto>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public GetOnPageSettingsHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<OnPageSettingsDto>> Handle(GetOnPageSettingsRequest request, CancellationToken cancellationToken)
    {
        var settings = await _serviceContainer.OnPageSettingsService
            .GetAsync(_currentUser.OrganizationId, _currentUser.UserId, request.WebsiteId, cancellationToken).ConfigureAwait(false);
        return ApiResponse<OnPageSettingsDto>.Ok(settings);
    }
}

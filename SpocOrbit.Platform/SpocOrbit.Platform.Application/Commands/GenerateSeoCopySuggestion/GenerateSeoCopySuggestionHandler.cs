using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Seo;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;
using MediatR;

namespace SpocOrbit.Platform.Application.Commands.GenerateSeoCopySuggestion;

public class GenerateSeoCopySuggestionHandler : IRequestHandler<GenerateSeoCopySuggestionRequest, ApiResponse<SeoCopySuggestionDto>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public GenerateSeoCopySuggestionHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<SeoCopySuggestionDto>> Handle(GenerateSeoCopySuggestionRequest request, CancellationToken cancellationToken)
    {
        var result = await _serviceContainer.SeoService
            .GenerateCopySuggestionAsync(_currentUser.OrganizationId, request.WebsiteId, request.FindingId, cancellationToken)
            .ConfigureAwait(false);
        return ApiResponse<SeoCopySuggestionDto>.Ok(result);
    }
}

using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.PageFacts;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;
using MediatR;

namespace SpocOrbit.Platform.Application.Commands.StartPageFactsExtraction;

public class StartPageFactsExtractionHandler : IRequestHandler<StartPageFactsExtractionRequest, ApiResponse<StartExtractionResponse>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public StartPageFactsExtractionHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<StartExtractionResponse>> Handle(StartPageFactsExtractionRequest request, CancellationToken cancellationToken)
    {
        var result = await _serviceContainer.PageFactsService
            .StartExtractionAsync(_currentUser.OrganizationId, request.WebsiteId, request.AuditId, request.RetryFailedOnly, cancellationToken)
            .ConfigureAwait(false);
        return ApiResponse<StartExtractionResponse>.Ok(result);
    }
}

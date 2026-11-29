using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.PageFacts;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;
using MediatR;

namespace SpocOrbit.Platform.Application.Queries.GetExtractionSummary;

public class GetExtractionSummaryHandler : IRequestHandler<GetExtractionSummaryRequest, ApiResponse<ExtractionSummaryDto>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public GetExtractionSummaryHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<ExtractionSummaryDto>> Handle(GetExtractionSummaryRequest request, CancellationToken cancellationToken)
    {
        var result = await _serviceContainer.PageFactsService
            .GetSummaryAsync(_currentUser.OrganizationId, request.WebsiteId, request.AuditId, cancellationToken)
            .ConfigureAwait(false);
        return ApiResponse<ExtractionSummaryDto>.Ok(result);
    }
}

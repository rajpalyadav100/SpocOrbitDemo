using MediatR;
using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.StructuredData;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;

namespace SpocOrbit.Platform.Application.Queries.GetStructuredDataSummary;

public class GetStructuredDataSummaryHandler : IRequestHandler<GetStructuredDataSummaryRequest, ApiResponse<StructuredDataSummaryDto>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public GetStructuredDataSummaryHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<StructuredDataSummaryDto>> Handle(GetStructuredDataSummaryRequest request, CancellationToken cancellationToken)
    {
        var result = await _serviceContainer.StructuredDataService
            .GetSummaryAsync(_currentUser.OrganizationId, request.WebsiteId, request.AuditId, cancellationToken).ConfigureAwait(false);
        return ApiResponse<StructuredDataSummaryDto>.Ok(result);
    }
}

using MediatR;
using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.StructuredData;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;

namespace SpocOrbit.Platform.Application.Queries.GetStructuredDataEntity;

public class GetStructuredDataEntityHandler : IRequestHandler<GetStructuredDataEntityRequest, ApiResponse<StructuredDataEntityDetailDto>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public GetStructuredDataEntityHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<StructuredDataEntityDetailDto>> Handle(GetStructuredDataEntityRequest request, CancellationToken cancellationToken)
    {
        var result = await _serviceContainer.StructuredDataService
            .GetEntityAsync(_currentUser.OrganizationId, request.WebsiteId, request.AuditId, request.EntityId, cancellationToken).ConfigureAwait(false);
        return ApiResponse<StructuredDataEntityDetailDto>.Ok(result);
    }
}

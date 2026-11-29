using MediatR;
using SpocOrbit.Platform.Application.Models.AuditHistory;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;

namespace SpocOrbit.Platform.Application.Queries.GetAuditComparison;

public class GetAuditComparisonHandler : IRequestHandler<GetAuditComparisonRequest, ApiResponse<AuditComparisonDto>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public GetAuditComparisonHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<AuditComparisonDto>> Handle(GetAuditComparisonRequest request, CancellationToken cancellationToken)
    {
        var result = await _serviceContainer.AuditHistoryService
            .GetComparisonAsync(_currentUser.OrganizationId, request.WebsiteId, request.ComparisonId, request.Classification, cancellationToken)
            .ConfigureAwait(false);
        return ApiResponse<AuditComparisonDto>.Ok(result);
    }
}

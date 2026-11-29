using MediatR;
using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Performance;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;

namespace SpocOrbit.Platform.Application.Queries.GetPerformanceCoreWebVitals;

public class GetPerformanceCoreWebVitalsHandler : IRequestHandler<GetPerformanceCoreWebVitalsRequest, ApiResponse<PerformanceCwvDto>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public GetPerformanceCoreWebVitalsHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<PerformanceCwvDto>> Handle(GetPerformanceCoreWebVitalsRequest request, CancellationToken cancellationToken)
    {
        var filter = new PerformanceCwvFilter(request.AuditId, request.PageId, request.Device, request.MeasurementType, request.DateFrom, request.DateTo);
        var result = await _serviceContainer.PerformanceService.GetCoreWebVitalsAsync(_currentUser.OrganizationId, request.WebsiteId, filter, cancellationToken).ConfigureAwait(false);
        return ApiResponse<PerformanceCwvDto>.Ok(result);
    }
}

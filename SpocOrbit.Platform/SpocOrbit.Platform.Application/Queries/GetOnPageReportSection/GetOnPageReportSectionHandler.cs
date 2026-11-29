using MediatR;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.OnPageReports;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;

namespace SpocOrbit.Platform.Application.Queries.GetOnPageReportSection;

public class GetOnPageReportSectionHandler : IRequestHandler<GetOnPageReportSectionRequest, ApiResponse<OnPageReportSectionDto>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public GetOnPageReportSectionHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<OnPageReportSectionDto>> Handle(GetOnPageReportSectionRequest request, CancellationToken cancellationToken)
    {
        var result = await _serviceContainer.OnPageReportService
            .GetSectionAsync(_currentUser.OrganizationId, request.ReportId, request.SectionKey, cancellationToken)
            .ConfigureAwait(false);
        return ApiResponse<OnPageReportSectionDto>.Ok(result);
    }
}

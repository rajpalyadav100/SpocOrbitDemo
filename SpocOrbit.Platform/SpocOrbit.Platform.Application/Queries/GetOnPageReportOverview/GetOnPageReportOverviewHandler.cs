using MediatR;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.OnPageReports;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;

namespace SpocOrbit.Platform.Application.Queries.GetOnPageReportOverview;

public class GetOnPageReportOverviewHandler : IRequestHandler<GetOnPageReportOverviewRequest, ApiResponse<OnPageReportOverviewDto>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public GetOnPageReportOverviewHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<OnPageReportOverviewDto>> Handle(GetOnPageReportOverviewRequest request, CancellationToken cancellationToken)
    {
        var result = await _serviceContainer.OnPageReportService
            .GetOverviewAsync(_currentUser.OrganizationId, request.WebsiteId, request.From, request.To, cancellationToken)
            .ConfigureAwait(false);
        return ApiResponse<OnPageReportOverviewDto>.Ok(result);
    }
}

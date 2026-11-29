using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Notifications;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;
using MediatR;

namespace SpocOrbit.Platform.Application.Queries.GetWeeklyReports;

public class GetWeeklyReportsRequest : IRequest<ApiResponse<IReadOnlyList<WeeklyReportDto>>>
{
    public Guid WebsiteId { get; set; }
    public int Limit { get; set; } = 20;
}

public class GetWeeklyReportsHandler : IRequestHandler<GetWeeklyReportsRequest, ApiResponse<IReadOnlyList<WeeklyReportDto>>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public GetWeeklyReportsHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<IReadOnlyList<WeeklyReportDto>>> Handle(GetWeeklyReportsRequest request, CancellationToken cancellationToken)
    {
        var result = await _serviceContainer.ReportingService
            .GetReportsAsync(_currentUser.OrganizationId, request.WebsiteId, request.Limit, cancellationToken)
            .ConfigureAwait(false);
        return ApiResponse<IReadOnlyList<WeeklyReportDto>>.Ok(result);
    }
}

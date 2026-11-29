using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Notifications;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;
using MediatR;

namespace SpocOrbit.Platform.Application.Queries.GetWeeklyReportDetail;

public sealed record WeeklyReportDetailDto(WeeklyReportDto Report, IReadOnlyList<DeliveryStatusDto> Deliveries);

public class GetWeeklyReportDetailRequest : IRequest<ApiResponse<WeeklyReportDetailDto>>
{
    public Guid ReportId { get; set; }
}

public class GetWeeklyReportDetailHandler : IRequestHandler<GetWeeklyReportDetailRequest, ApiResponse<WeeklyReportDetailDto>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public GetWeeklyReportDetailHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<WeeklyReportDetailDto>> Handle(GetWeeklyReportDetailRequest request, CancellationToken cancellationToken)
    {
        var report = await _serviceContainer.ReportingService
            .GetReportAsync(_currentUser.OrganizationId, request.ReportId, cancellationToken)
            .ConfigureAwait(false);
        var deliveries = await _serviceContainer.ReportingService
            .GetDeliveryStatusAsync(_currentUser.OrganizationId, request.ReportId, cancellationToken)
            .ConfigureAwait(false);
        return ApiResponse<WeeklyReportDetailDto>.Ok(new WeeklyReportDetailDto(report, deliveries));
    }
}

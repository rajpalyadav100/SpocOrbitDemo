using MediatR;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.OnPageReports;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;

namespace SpocOrbit.Platform.Application.Commands.ShareOnPageReport;

public class ShareOnPageReportHandler : IRequestHandler<ShareOnPageReportRequest, ApiResponse<OnPageReportShareResultDto>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public ShareOnPageReportHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<OnPageReportShareResultDto>> Handle(ShareOnPageReportRequest request, CancellationToken cancellationToken)
    {
        var result = await _serviceContainer.OnPageReportNotifier
            .ShareAsync(_currentUser.OrganizationId, _currentUser.UserId, request.ReportId, new OnPageReportShareInput(request.Recipients, request.Message), cancellationToken)
            .ConfigureAwait(false);
        return ApiResponse<OnPageReportShareResultDto>.Ok(result);
    }
}

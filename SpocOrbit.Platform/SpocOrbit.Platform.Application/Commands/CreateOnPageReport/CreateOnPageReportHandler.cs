using MediatR;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.OnPageReports;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;

namespace SpocOrbit.Platform.Application.Commands.CreateOnPageReport;

public class CreateOnPageReportHandler : IRequestHandler<CreateOnPageReportRequest, ApiResponse<OnPageReportDto>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public CreateOnPageReportHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<OnPageReportDto>> Handle(CreateOnPageReportRequest request, CancellationToken cancellationToken)
    {
        var result = await _serviceContainer.OnPageReportService
            .CreateAsync(_currentUser.OrganizationId, _currentUser.UserId, request.ToConfig(), request.IdempotencyKey, cancellationToken)
            .ConfigureAwait(false);
        return ApiResponse<OnPageReportDto>.Ok(result);
    }
}

using MediatR;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.OnPageReports;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;

namespace SpocOrbit.Platform.Application.Commands.ValidateOnPageReport;

public class ValidateOnPageReportHandler : IRequestHandler<ValidateOnPageReportRequest, ApiResponse<OnPageReportValidationDto>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public ValidateOnPageReportHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<OnPageReportValidationDto>> Handle(ValidateOnPageReportRequest request, CancellationToken cancellationToken)
    {
        var result = await _serviceContainer.OnPageReportService
            .ValidateAsync(_currentUser.OrganizationId, request.ToConfig(), cancellationToken)
            .ConfigureAwait(false);
        return ApiResponse<OnPageReportValidationDto>.Ok(result);
    }
}

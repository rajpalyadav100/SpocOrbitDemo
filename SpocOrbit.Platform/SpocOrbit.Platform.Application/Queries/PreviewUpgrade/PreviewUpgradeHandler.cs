using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Billing;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;
using MediatR;

namespace SpocOrbit.Platform.Application.Queries.PreviewUpgrade;

public class PreviewUpgradeHandler : IRequestHandler<PreviewUpgradeRequest, ApiResponse<UpgradePreviewResponse>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public PreviewUpgradeHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<UpgradePreviewResponse>> Handle(PreviewUpgradeRequest request, CancellationToken cancellationToken)
    {
        var preview = await _serviceContainer.BillingService
            .PreviewUpgradeAsync(BillingActor.From(_currentUser), request.PlanCode, request.Interval, cancellationToken)
            .ConfigureAwait(false);
        return ApiResponse<UpgradePreviewResponse>.Ok(preview);
    }
}

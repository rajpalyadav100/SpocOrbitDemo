using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Billing;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;
using MediatR;

namespace SpocOrbit.Platform.Application.Commands.CancelSubscription;

/// <summary>BILL-XXX: Owner-only end-of-period cancellation.</summary>
public class CancelSubscriptionHandler : IRequestHandler<CancelSubscriptionRequest, ApiResponse<SubscriptionCancellationResponse>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public CancelSubscriptionHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<SubscriptionCancellationResponse>> Handle(CancelSubscriptionRequest request, CancellationToken cancellationToken)
    {
        var result = await _serviceContainer.BillingService
            .CancelSubscriptionAsync(BillingActor.From(_currentUser), cancellationToken)
            .ConfigureAwait(false);
        return ApiResponse<SubscriptionCancellationResponse>.Ok(result,
            "Your subscription is scheduled to cancel at the end of the current billing period.");
    }
}

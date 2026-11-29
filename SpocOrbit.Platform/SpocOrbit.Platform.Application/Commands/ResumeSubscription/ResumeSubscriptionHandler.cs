using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Billing;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;
using MediatR;

namespace SpocOrbit.Platform.Application.Commands.ResumeSubscription;

/// <summary>BILL-XXX: Owner-only reactivation of a subscription whose cancellation is scheduled.</summary>
public class ResumeSubscriptionHandler : IRequestHandler<ResumeSubscriptionRequest, ApiResponse<SubscriptionCancellationResponse>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public ResumeSubscriptionHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<SubscriptionCancellationResponse>> Handle(ResumeSubscriptionRequest request, CancellationToken cancellationToken)
    {
        var result = await _serviceContainer.BillingService
            .ResumeSubscriptionAsync(BillingActor.From(_currentUser), cancellationToken)
            .ConfigureAwait(false);
        return ApiResponse<SubscriptionCancellationResponse>.Ok(result, "The scheduled cancellation was withdrawn; your plan stays active.");
    }
}

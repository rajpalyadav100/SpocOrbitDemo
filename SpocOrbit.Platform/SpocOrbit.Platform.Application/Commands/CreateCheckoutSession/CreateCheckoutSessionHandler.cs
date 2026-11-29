using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Billing;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;
using MediatR;

namespace SpocOrbit.Platform.Application.Commands.CreateCheckoutSession;

public class CreateCheckoutSessionHandler : IRequestHandler<CreateCheckoutSessionRequest, ApiResponse<CheckoutSessionResponse>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public CreateCheckoutSessionHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<CheckoutSessionResponse>> Handle(CreateCheckoutSessionRequest request, CancellationToken cancellationToken)
    {
        var session = await _serviceContainer.BillingService
            .CreateCheckoutSessionAsync(BillingActor.From(_currentUser),
                new CheckoutSessionInput(request.PlanCode, request.Interval, request.IdempotencyKey), cancellationToken)
            .ConfigureAwait(false);
        return ApiResponse<CheckoutSessionResponse>.Ok(session, "Checkout session ready.");
    }
}

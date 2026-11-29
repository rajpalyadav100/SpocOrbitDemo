using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Billing;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;
using MediatR;

namespace SpocOrbit.Platform.Application.Commands.CancelCheckoutSession;

/// <summary>DG-FIX-BILL-003: closes an abandoned checkout session.</summary>
public class CancelCheckoutSessionHandler : IRequestHandler<CancelCheckoutSessionRequest, ApiResponse<bool>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public CancelCheckoutSessionHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<bool>> Handle(CancelCheckoutSessionRequest request, CancellationToken cancellationToken)
    {
        await _serviceContainer.BillingService
            .CancelCheckoutSessionAsync(BillingActor.From(_currentUser), request.SessionId, cancellationToken)
            .ConfigureAwait(false);
        return ApiResponse<bool>.Ok(true, "Checkout cancelled.");
    }
}

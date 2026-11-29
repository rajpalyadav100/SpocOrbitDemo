using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Billing;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;
using MediatR;

namespace SpocOrbit.Platform.Application.Queries.GetCheckoutSession;

public class GetCheckoutSessionHandler : IRequestHandler<GetCheckoutSessionRequest, ApiResponse<CheckoutSessionResponse>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public GetCheckoutSessionHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<CheckoutSessionResponse>> Handle(GetCheckoutSessionRequest request, CancellationToken cancellationToken)
    {
        var session = await _serviceContainer.BillingService
            .GetCheckoutSessionAsync(BillingActor.From(_currentUser), request.SessionId, cancellationToken)
            .ConfigureAwait(false);
        return ApiResponse<CheckoutSessionResponse>.Ok(session);
    }
}

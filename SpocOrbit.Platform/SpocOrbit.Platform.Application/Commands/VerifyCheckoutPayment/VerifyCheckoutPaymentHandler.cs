using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Billing;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;
using MediatR;

namespace SpocOrbit.Platform.Application.Commands.VerifyCheckoutPayment;

public class VerifyCheckoutPaymentHandler : IRequestHandler<VerifyCheckoutPaymentRequest, ApiResponse<VerifyPaymentResponse>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public VerifyCheckoutPaymentHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<VerifyPaymentResponse>> Handle(VerifyCheckoutPaymentRequest request, CancellationToken cancellationToken)
    {
        var result = await _serviceContainer.BillingService
            .VerifyCheckoutPaymentAsync(BillingActor.From(_currentUser), request.SessionId,
                new VerifyPaymentInput(request.RazorpayPaymentId, request.RazorpayOrderId, request.RazorpaySignature), cancellationToken)
            .ConfigureAwait(false);
        return ApiResponse<VerifyPaymentResponse>.Ok(result, "Payment verified.");
    }
}

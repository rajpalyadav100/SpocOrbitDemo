using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Billing;
using MediatR;

namespace SpocOrbit.Platform.Application.Commands.VerifyCheckoutPayment;

/// <summary>BE-BILL-002: the values from the Razorpay Checkout success handler. Verifying never changes the plan by itself;
/// no organization id is accepted from the client.</summary>
public class VerifyCheckoutPaymentRequest : IRequest<ApiResponse<VerifyPaymentResponse>>
{
    /// <summary>From the route (set by the controller, not bound from the body).</summary>
    public Guid SessionId { get; set; }

    public string RazorpayPaymentId { get; set; } = string.Empty;
    public string RazorpayOrderId { get; set; } = string.Empty;
    public string RazorpaySignature { get; set; } = string.Empty;
}

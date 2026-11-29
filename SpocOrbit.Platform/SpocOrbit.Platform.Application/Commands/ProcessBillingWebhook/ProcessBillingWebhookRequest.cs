using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Billing;
using MediatR;

namespace SpocOrbit.Platform.Application.Commands.ProcessBillingWebhook;

/// <summary>BE-FIX-BILL-001: a provider webhook delivery. There is no user: the signature over the raw payload is the authentication.</summary>
public class ProcessBillingWebhookRequest : IRequest<ApiResponse<WebhookResult>>
{
    public string Provider { get; set; } = string.Empty;

    /// <summary>The raw request body, exactly as received (the signature covers these bytes).</summary>
    public string Payload { get; set; } = string.Empty;

    public string? Signature { get; set; }

    /// <summary>BE-BILL-002: the <c>x-razorpay-event-id</c> header (Razorpay carries the event id outside the body).</summary>
    public string? EventId { get; set; }
}

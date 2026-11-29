using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Billing;
using MediatR;

namespace SpocOrbit.Platform.Application.Commands.CreateCheckoutSession;

/// <summary>BE-FIX-BILL-001: starts a provider-hosted checkout for an upgrade. No price, return URL or organization id is accepted from the client.</summary>
public class CreateCheckoutSessionRequest : IRequest<ApiResponse<CheckoutSessionResponse>>
{
    public string PlanCode { get; set; } = string.Empty;
    public string? Interval { get; set; }

    /// <summary>From the <c>Idempotency-Key</c> header (set by the controller, not bound from the body).</summary>
    public string? IdempotencyKey { get; set; }
}

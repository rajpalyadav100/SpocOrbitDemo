using Asp.Versioning;
using SpocOrbit.Platform.Application.Commands.CancelCheckoutSession;
using SpocOrbit.Platform.Application.Commands.CreateCheckoutSession;
using SpocOrbit.Platform.Application.Commands.CancelSubscription;
using SpocOrbit.Platform.Application.Commands.ProcessBillingWebhook;
using SpocOrbit.Platform.Application.Commands.ResumeSubscription;
using SpocOrbit.Platform.Application.Commands.VerifyCheckoutPayment;
using SpocOrbit.Platform.Application.Queries.GetCheckoutSession;
using SpocOrbit.Platform.Application.Queries.PreviewUpgrade;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;

namespace SpocOrbit.Platform.WebApi.Controllers.v1;

/// <summary>
/// Plan upgrade through provider-hosted checkout (BE-FIX-BILL-001). Thin controller: dispatches through MediatR.
/// The Owner check is made in the service so a non-Owner gets the coded BILLING.OWNER_REQUIRED error.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/billing")]
[Authorize]
public sealed class BillingController : ControllerBase
{
    private const string ProviderSignatureHeader = "Stripe-Signature";
    private const string RazorpayProvider = "razorpay";
    private const string RazorpaySignatureHeader = "X-Razorpay-Signature";
    private const string RazorpayEventIdHeader = "x-razorpay-event-id";
    private const long WebhookMaxBodyBytes = 1_048_576;

    private ISender? _mediator;
    private ISender Mediator => _mediator ??= HttpContext.RequestServices.GetRequiredService<ISender>();

    /// <summary>What an upgrade to a plan would cost and change (Owner only).</summary>
    [HttpPost("upgrade/preview")]
    public async Task<IActionResult> Preview([FromBody] PreviewUpgradeRequest request, CancellationToken ct) =>
        Ok(await Mediator.Send(request, ct).ConfigureAwait(false));

    /// <summary>Creates (or returns the open) provider checkout session for an upgrade (Owner only, Idempotency-Key required).</summary>
    [HttpPost("checkout-sessions")]
    public async Task<IActionResult> CreateCheckoutSession(
        [FromBody] CreateCheckoutSessionRequest request,
        [FromHeader(Name = "Idempotency-Key")] string? idempotencyKey,
        CancellationToken ct)
    {
        request.IdempotencyKey = idempotencyKey;
        return StatusCode(StatusCodes.Status201Created, await Mediator.Send(request, ct).ConfigureAwait(false));
    }

    /// <summary>Status of one of the caller's checkout sessions (Owner only).</summary>
    [HttpGet("checkout-sessions/{sessionId:guid}")]
    public async Task<IActionResult> GetCheckoutSession(Guid sessionId, CancellationToken ct) =>
        Ok(await Mediator.Send(new GetCheckoutSessionRequest { SessionId = sessionId }, ct).ConfigureAwait(false));

    /// <summary>DG-FIX-BILL-003: closes an abandoned Open checkout session (Owner only) so a different plan can be chosen.</summary>
    [HttpPost("checkout-sessions/{sessionId:guid}/cancel")]
    public async Task<IActionResult> CancelCheckoutSession(Guid sessionId, CancellationToken ct) =>
        Ok(await Mediator.Send(new CancelCheckoutSessionRequest { SessionId = sessionId }, ct).ConfigureAwait(false));

    /// <summary>Razorpay Checkout success values (BE-BILL-002, Owner only). Moves the session to PaymentVerified; the plan changes only when Razorpay confirms the subscription.</summary>
    [HttpPost("checkout-sessions/{sessionId:guid}/verify")]
    public async Task<IActionResult> VerifyCheckoutPayment(Guid sessionId, [FromBody] VerifyCheckoutPaymentRequest request, CancellationToken ct)
    {
        request.SessionId = sessionId;
        return Ok(await Mediator.Send(request, ct).ConfigureAwait(false));
    }

    /// <summary>BILL-XXX: schedules cancellation of the current paid plan at the end of the paid period (Owner only).
    /// Optional body <c>{ "cancellationTiming": "period_end" }</c>; the organization comes from the token. Returns
    /// <c>cancelAt</c> / <c>accessUntil</c>. 409 when there is no paid plan, the cancellation is already scheduled, the
    /// period has ended or a checkout is in progress; 403 for non-Owners.</summary>
    [HttpPost("subscription/cancel")]
    public async Task<IActionResult> CancelSubscription([FromBody(EmptyBodyBehavior = Microsoft.AspNetCore.Mvc.ModelBinding.EmptyBodyBehavior.Allow)] CancelSubscriptionRequest? request, CancellationToken ct) =>
        Ok(await Mediator.Send(request ?? new CancelSubscriptionRequest(), ct).ConfigureAwait(false));

    /// <summary>BILL-XXX: withdraws a scheduled cancellation while the paid period is still running (Owner only).
    /// After the period ends a new checkout is required (409 BILLING.SUBSCRIPTION_ENDED).</summary>
    [HttpPost("subscription/resume")]
    public async Task<IActionResult> ResumeSubscription(CancellationToken ct) =>
        Ok(await Mediator.Send(new ResumeSubscriptionRequest(), ct).ConfigureAwait(false));

    /// <summary>Provider webhook. No user: the signature over the raw body authenticates the call. The body is read raw, before any
    /// model binding. A provider that is not the active one (e.g. Stripe while disabled) gets 404 from the service.</summary>
    [HttpPost("webhooks/{provider}")]
    [AllowAnonymous]
    [RequestSizeLimit(WebhookMaxBodyBytes)]
    public async Task<IActionResult> Webhook(string provider, CancellationToken ct)
    {
        using var reader = new StreamReader(Request.Body);
        var payload = await reader.ReadToEndAsync(ct).ConfigureAwait(false);
        var isRazorpay = string.Equals(provider, RazorpayProvider, StringComparison.OrdinalIgnoreCase);
        var signature = Request.Headers[isRazorpay ? RazorpaySignatureHeader : ProviderSignatureHeader].ToString();
        var eventId = isRazorpay ? Request.Headers[RazorpayEventIdHeader].ToString() : null;
        return Ok(await Mediator.Send(new ProcessBillingWebhookRequest { Provider = provider, Payload = payload, Signature = signature, EventId = eventId }, ct).ConfigureAwait(false));
    }
}

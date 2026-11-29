using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Billing;
using MediatR;

namespace SpocOrbit.Platform.Application.Queries.GetCheckoutSession;

/// <summary>BE-FIX-BILL-001: status of one of the caller's checkout sessions (asks the provider if the webhook has not arrived).</summary>
public class GetCheckoutSessionRequest : IRequest<ApiResponse<CheckoutSessionResponse>>
{
    public Guid SessionId { get; set; }
}

using SpocOrbit.Platform.Application.Models.BaseResponse;
using MediatR;

namespace SpocOrbit.Platform.Application.Commands.CancelCheckoutSession;

/// <summary>DG-FIX-BILL-003: the customer abandoned checkout. The session id comes from the route; the tenant from the JWT.</summary>
public class CancelCheckoutSessionRequest : IRequest<ApiResponse<bool>>
{
    public Guid SessionId { get; set; }
}

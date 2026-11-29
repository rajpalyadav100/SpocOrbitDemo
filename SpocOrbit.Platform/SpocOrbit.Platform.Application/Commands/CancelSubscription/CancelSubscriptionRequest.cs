using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Billing;
using MediatR;

namespace SpocOrbit.Platform.Application.Commands.CancelSubscription;

/// <summary>BILL-XXX: schedules cancellation of the current paid plan at the end of the paid period.
/// The organization comes from the JWT, never from the body.</summary>
public class CancelSubscriptionRequest : IRequest<ApiResponse<SubscriptionCancellationResponse>>
{
    /// <summary>Only <c>period_end</c> is supported (product policy); optional, defaults to it.</summary>
    public string? CancellationTiming { get; set; }
}

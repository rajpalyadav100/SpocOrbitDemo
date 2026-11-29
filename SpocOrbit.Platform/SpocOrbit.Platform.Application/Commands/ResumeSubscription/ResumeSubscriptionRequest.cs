using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Billing;
using MediatR;

namespace SpocOrbit.Platform.Application.Commands.ResumeSubscription;

/// <summary>BILL-XXX: withdraws a scheduled cancellation before the period ends. No body; the organization comes from the JWT.</summary>
public class ResumeSubscriptionRequest : IRequest<ApiResponse<SubscriptionCancellationResponse>>
{
}

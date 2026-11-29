using FluentValidation;

namespace SpocOrbit.Platform.Application.Commands.CancelSubscription;

/// <summary>BILL-XXX: immediate cancellation is not offered; only end-of-period.</summary>
public class CancelSubscriptionRequestValidator : AbstractValidator<CancelSubscriptionRequest>
{
    public const string PeriodEnd = "period_end";

    public CancelSubscriptionRequestValidator() =>
        RuleFor(x => x.CancellationTiming)
            .Must(t => string.IsNullOrWhiteSpace(t) || string.Equals(t.Trim(), PeriodEnd, StringComparison.OrdinalIgnoreCase))
            .WithMessage("Only cancellation at the end of the billing period (period_end) is supported.");
}

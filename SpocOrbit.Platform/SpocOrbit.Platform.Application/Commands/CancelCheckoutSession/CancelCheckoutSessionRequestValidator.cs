using FluentValidation;

namespace SpocOrbit.Platform.Application.Commands.CancelCheckoutSession;

public class CancelCheckoutSessionRequestValidator : AbstractValidator<CancelCheckoutSessionRequest>
{
    public CancelCheckoutSessionRequestValidator() => RuleFor(x => x.SessionId).NotEmpty();
}

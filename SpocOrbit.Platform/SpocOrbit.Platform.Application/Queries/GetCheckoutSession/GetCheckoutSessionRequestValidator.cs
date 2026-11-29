using FluentValidation;

namespace SpocOrbit.Platform.Application.Queries.GetCheckoutSession;

public class GetCheckoutSessionRequestValidator : AbstractValidator<GetCheckoutSessionRequest>
{
    public GetCheckoutSessionRequestValidator()
    {
        RuleFor(x => x.SessionId).NotEmpty().WithMessage("Session id is required.");
    }
}

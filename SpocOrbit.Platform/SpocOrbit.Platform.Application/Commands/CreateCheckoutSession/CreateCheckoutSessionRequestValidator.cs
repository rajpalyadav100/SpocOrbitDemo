using FluentValidation;

namespace SpocOrbit.Platform.Application.Commands.CreateCheckoutSession;

public class CreateCheckoutSessionRequestValidator : AbstractValidator<CreateCheckoutSessionRequest>
{
    public CreateCheckoutSessionRequestValidator()
    {
        RuleFor(x => x.PlanCode).NotEmpty().WithMessage("Plan code is required.").MaximumLength(30);
        RuleFor(x => x.Interval).Must(i => string.IsNullOrWhiteSpace(i) || string.Equals(i, "Month", StringComparison.OrdinalIgnoreCase))
            .WithMessage("Only monthly billing is available.");
        RuleFor(x => x.IdempotencyKey).MaximumLength(100);
    }
}

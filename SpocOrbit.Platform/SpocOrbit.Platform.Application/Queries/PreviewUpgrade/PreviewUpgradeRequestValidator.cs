using FluentValidation;

namespace SpocOrbit.Platform.Application.Queries.PreviewUpgrade;

public class PreviewUpgradeRequestValidator : AbstractValidator<PreviewUpgradeRequest>
{
    public PreviewUpgradeRequestValidator()
    {
        RuleFor(x => x.PlanCode).NotEmpty().WithMessage("Plan code is required.").MaximumLength(30);
        RuleFor(x => x.Interval).Must(i => string.IsNullOrWhiteSpace(i) || string.Equals(i, "Month", StringComparison.OrdinalIgnoreCase))
            .WithMessage("Only monthly billing is available.");
    }
}

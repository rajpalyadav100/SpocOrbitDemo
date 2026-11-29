using SpocOrbit.Platform.Application.Queries.Ping;
using FluentValidation;

namespace SpocOrbit.Platform.Application.Validators;

public sealed class PingQueryValidator : AbstractValidator<PingQuery>
{
    public PingQueryValidator()
    {
        RuleFor(x => x.Name)
            .MaximumLength(100)
            .WithMessage("Name must be 100 characters or fewer.");
    }
}

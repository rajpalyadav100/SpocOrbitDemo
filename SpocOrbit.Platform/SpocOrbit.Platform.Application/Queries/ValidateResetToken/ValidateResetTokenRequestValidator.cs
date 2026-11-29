using FluentValidation;

namespace SpocOrbit.Platform.Application.Queries.ValidateResetToken;

/// <summary>UTH-001: the token must be present and of a sane length.</summary>
public class ValidateResetTokenRequestValidator : AbstractValidator<ValidateResetTokenRequest>
{
    public ValidateResetTokenRequestValidator()
    {
        RuleFor(x => x.Token).NotEmpty().WithMessage("The reset token is required.").MaximumLength(256);
    }
}

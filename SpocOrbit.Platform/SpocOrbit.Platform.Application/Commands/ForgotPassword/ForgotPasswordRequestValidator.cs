using FluentValidation;

namespace SpocOrbit.Platform.Application.Commands.ForgotPassword;

/// <summary>UTH-001: shape checks only; eligibility is decided (silently) by the service.</summary>
public class ForgotPasswordRequestValidator : AbstractValidator<ForgotPasswordRequest>
{
    public ForgotPasswordRequestValidator()
    {
        RuleFor(x => x.Email)
            .NotEmpty().WithMessage("Email is required.")
            .MaximumLength(256).WithMessage("Email must be 256 characters or fewer.")
            .EmailAddress().WithMessage("Enter a valid email address.");
    }
}

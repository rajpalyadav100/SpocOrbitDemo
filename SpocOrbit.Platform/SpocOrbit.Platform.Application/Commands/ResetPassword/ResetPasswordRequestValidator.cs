using SpocOrbit.Platform.Application.Validators;
using FluentValidation;

namespace SpocOrbit.Platform.Application.Commands.ResetPassword;

/// <summary>UTH-001: token presence, shared password policy and confirmation match.</summary>
public class ResetPasswordRequestValidator : AbstractValidator<ResetPasswordRequest>
{
    public ResetPasswordRequestValidator()
    {
        RuleFor(x => x.Token).NotEmpty().WithMessage("The reset token is required.").MaximumLength(256);
        RuleFor(x => x.NewPassword).MeetsPasswordPolicy();
        RuleFor(x => x.ConfirmPassword)
            .NotEmpty().WithMessage("Confirm your new password.")
            .Equal(x => x.NewPassword).WithMessage("Passwords do not match.");
    }
}

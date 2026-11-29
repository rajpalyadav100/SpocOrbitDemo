using SpocOrbit.Platform.Application.Validators;
using FluentValidation;

namespace SpocOrbit.Platform.Application.Commands.ChangePassword;

/// <summary>UTH-001: current password presence, shared password policy, confirmation match and "must differ" rule.</summary>
public class ChangePasswordRequestValidator : AbstractValidator<ChangePasswordRequest>
{
    public ChangePasswordRequestValidator()
    {
        RuleFor(x => x.CurrentPassword).NotEmpty().WithMessage("Current password is required.");
        RuleFor(x => x.NewPassword)
            .MeetsPasswordPolicy()
            .NotEqual(x => x.CurrentPassword).WithMessage("New password must be different from your current password.");
        RuleFor(x => x.ConfirmPassword)
            .NotEmpty().WithMessage("Confirm your new password.")
            .Equal(x => x.NewPassword).WithMessage("Passwords do not match.");
    }
}

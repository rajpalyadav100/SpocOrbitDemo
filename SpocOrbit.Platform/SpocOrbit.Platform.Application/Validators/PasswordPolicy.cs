using FluentValidation;

namespace SpocOrbit.Platform.Application.Validators;

/// <summary>UTH-001: the single authoritative password policy shared by Reset Password and Change Password.
/// Messages mirror the web app's live checklist so each failed rule can be shown next to its item.</summary>
public static class PasswordPolicy
{
    /// <summary>Minimum number of characters.</summary>
    public const int MinLength = 8;

    /// <summary>Upper bound that keeps hashing cost bounded.</summary>
    public const int MaxLength = 128;

    /// <summary>Applies every policy rule to a new-password property. All failed rules are reported, not just the first.</summary>
    public static IRuleBuilderOptions<T, string> MeetsPasswordPolicy<T>(this IRuleBuilder<T, string> rule) =>
        rule.NotEmpty().WithMessage("Password is required.")
            .MaximumLength(MaxLength).WithMessage($"Use at most {MaxLength} characters.")
            .Must(p => p is not null && p.Length >= MinLength).WithMessage($"Be at least {MinLength} characters long.")
            .Must(p => p is not null && p.Any(char.IsUpper)).WithMessage("Include at least one uppercase letter (A-Z).")
            .Must(p => p is not null && p.Any(char.IsLower)).WithMessage("Include at least one lowercase letter (a-z).")
            .Must(p => p is not null && p.Any(char.IsDigit)).WithMessage("Include at least one number (0-9).")
            .Must(p => p is not null && p.Any(c => !char.IsLetterOrDigit(c))).WithMessage("Include at least one special character (e.g. !@#$%).");
}

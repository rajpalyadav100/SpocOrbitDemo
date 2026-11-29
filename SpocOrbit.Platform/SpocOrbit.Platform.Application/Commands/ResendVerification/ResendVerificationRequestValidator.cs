using FluentValidation;

namespace SpocOrbit.Platform.Application.Commands.ResendVerification;

/// <summary>AUTH-002: shape checks only (same rules as Forgot Password); eligibility and throttling are decided silently by the service.</summary>
public class ResendVerificationRequestValidator : AbstractValidator<ResendVerificationRequest>
{
    public ResendVerificationRequestValidator()
    {
        RuleFor(x => x.Email)
            .NotEmpty().WithMessage("Email is required.")
            .MaximumLength(256).WithMessage("Email must be 256 characters or fewer.")
            .EmailAddress().WithMessage("Enter a valid email address.");
    }
}

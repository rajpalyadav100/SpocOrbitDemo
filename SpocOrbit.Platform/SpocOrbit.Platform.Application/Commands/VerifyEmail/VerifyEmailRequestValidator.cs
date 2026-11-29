using FluentValidation;

namespace SpocOrbit.Platform.Application.Commands.VerifyEmail;

/// <summary>AUTH-002: shape checks only (issued tokens are base64url); invalid / expired / used is decided by the service.</summary>
public class VerifyEmailRequestValidator : AbstractValidator<VerifyEmailRequest>
{
    public VerifyEmailRequestValidator()
    {
        RuleFor(x => x.Token)
            .NotEmpty().WithMessage("The verification token is required.")
            .MaximumLength(256).WithMessage("The verification token is invalid.")
            .Matches("^[A-Za-z0-9_-]+$").WithMessage("The verification token is invalid.");
    }
}

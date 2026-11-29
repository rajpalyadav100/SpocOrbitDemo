using SpocOrbit.Platform.Application.Verification;
using FluentValidation;

namespace SpocOrbit.Platform.Application.Commands.RequestVerification;

public class RequestVerificationRequestValidator : AbstractValidator<RequestVerificationRequest>
{
    public RequestVerificationRequestValidator()
    {
        RuleFor(x => x.FindingId).NotEmpty();
        RuleFor(x => x.IdempotencyKey).MaximumLength(VerificationLimits.MaxIdempotencyKeyLength)
            .WithMessage($"The Idempotency-Key header can be at most {VerificationLimits.MaxIdempotencyKeyLength} characters.");
    }
}

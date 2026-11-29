using FluentValidation;

namespace SpocOrbit.Platform.Application.Commands.ProcessBillingWebhook;

public class ProcessBillingWebhookRequestValidator : AbstractValidator<ProcessBillingWebhookRequest>
{
    public ProcessBillingWebhookRequestValidator()
    {
        RuleFor(x => x.Provider).NotEmpty().MaximumLength(20);
        RuleFor(x => x.Payload).NotEmpty().WithMessage("Webhook payload is required.");
    }
}

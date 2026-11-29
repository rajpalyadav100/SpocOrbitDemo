using FluentValidation;

namespace SpocOrbit.Platform.Application.Commands.VerifyCheckoutPayment;

public class VerifyCheckoutPaymentRequestValidator : AbstractValidator<VerifyCheckoutPaymentRequest>
{
    public VerifyCheckoutPaymentRequestValidator()
    {
        RuleFor(x => x.SessionId).NotEmpty();
        RuleFor(x => x.RazorpayPaymentId).NotEmpty().MaximumLength(50).Must(id => id.StartsWith("pay_", StringComparison.Ordinal))
            .WithMessage("Payment id is invalid.");
        RuleFor(x => x.RazorpayOrderId).NotEmpty().MaximumLength(50).Must(id => id.StartsWith("order_", StringComparison.Ordinal))
            .WithMessage("Order id is invalid.");
        RuleFor(x => x.RazorpaySignature).NotEmpty().MaximumLength(128);
    }
}

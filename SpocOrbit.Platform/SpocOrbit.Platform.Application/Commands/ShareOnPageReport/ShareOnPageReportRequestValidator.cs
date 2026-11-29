using FluentValidation;
using SpocOrbit.Platform.Application.Services;

namespace SpocOrbit.Platform.Application.Commands.ShareOnPageReport;

public class ShareOnPageReportRequestValidator : AbstractValidator<ShareOnPageReportRequest>
{
    public ShareOnPageReportRequestValidator()
    {
        RuleFor(x => x.ReportId).NotEmpty();
        RuleFor(x => x.Recipients).NotNull().Must(r => r is { Count: > 0 and <= OnPageReportNotifier.MaxShareRecipients })
            .WithMessage($"Choose between 1 and {OnPageReportNotifier.MaxShareRecipients} teammates.");
        RuleForEach(x => x.Recipients).NotEmpty().MaximumLength(320);
        RuleFor(x => x.Message).MaximumLength(OnPageReportNotifier.MaxShareMessageLength);
    }
}

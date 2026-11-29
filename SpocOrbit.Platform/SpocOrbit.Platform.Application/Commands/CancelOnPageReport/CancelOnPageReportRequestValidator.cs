using FluentValidation;

namespace SpocOrbit.Platform.Application.Commands.CancelOnPageReport;

public class CancelOnPageReportRequestValidator : AbstractValidator<CancelOnPageReportRequest>
{
    public CancelOnPageReportRequestValidator()
    {
        RuleFor(x => x.ReportId).NotEmpty();
    }
}

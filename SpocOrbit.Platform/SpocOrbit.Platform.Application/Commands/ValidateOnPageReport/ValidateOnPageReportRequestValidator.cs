using FluentValidation;
using SpocOrbit.Platform.Application.Models.OnPageReports;

namespace SpocOrbit.Platform.Application.Commands.ValidateOnPageReport;

public class ValidateOnPageReportRequestValidator : AbstractValidator<ValidateOnPageReportRequest>
{
    public ValidateOnPageReportRequestValidator()
    {
        OnPageReportConfigRules.Apply(this);
    }
}

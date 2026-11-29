using FluentValidation;
using SpocOrbit.Platform.Application.Models.OnPageReports;

namespace SpocOrbit.Platform.Application.Commands.CreateOnPageReport;

public class CreateOnPageReportRequestValidator : AbstractValidator<CreateOnPageReportRequest>
{
    public CreateOnPageReportRequestValidator()
    {
        OnPageReportConfigRules.Apply(this);
        RuleFor(x => x.IdempotencyKey).MaximumLength(OnPageReportRules.MaxIdempotencyKeyLength);
    }
}

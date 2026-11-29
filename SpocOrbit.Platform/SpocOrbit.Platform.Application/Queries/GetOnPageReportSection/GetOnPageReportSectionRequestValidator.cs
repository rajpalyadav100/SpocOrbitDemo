using FluentValidation;
using SpocOrbit.Platform.Application.Models.OnPageReports;

namespace SpocOrbit.Platform.Application.Queries.GetOnPageReportSection;

public class GetOnPageReportSectionRequestValidator : AbstractValidator<GetOnPageReportSectionRequest>
{
    public GetOnPageReportSectionRequestValidator()
    {
        RuleFor(x => x.ReportId).NotEmpty();
        RuleFor(x => x.SectionKey).NotEmpty().Must(k => OnPageReportRules.TryParseSection(k, out _)).WithMessage("Unknown report section.");
    }
}

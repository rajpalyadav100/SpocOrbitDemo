using FluentValidation;
using SpocOrbit.Platform.Application.Models.OnPageReports;

namespace SpocOrbit.Platform.Application.Queries.GetOnPageReport;

public class GetOnPageReportRequestValidator : AbstractValidator<GetOnPageReportRequest>
{
    public GetOnPageReportRequestValidator()
    {
        RuleFor(x => x.ReportId).NotEmpty();
    }
}

using FluentValidation;
using SpocOrbit.Platform.Application.Models.OnPageReports;

namespace SpocOrbit.Platform.Application.Queries.GetOnPageReportStatus;

public class GetOnPageReportStatusRequestValidator : AbstractValidator<GetOnPageReportStatusRequest>
{
    public GetOnPageReportStatusRequestValidator()
    {
        RuleFor(x => x.ReportId).NotEmpty();
    }
}

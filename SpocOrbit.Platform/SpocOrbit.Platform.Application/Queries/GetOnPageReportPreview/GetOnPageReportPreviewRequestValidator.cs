using FluentValidation;
using SpocOrbit.Platform.Application.Models.OnPageReports;

namespace SpocOrbit.Platform.Application.Queries.GetOnPageReportPreview;

public class GetOnPageReportPreviewRequestValidator : AbstractValidator<GetOnPageReportPreviewRequest>
{
    public GetOnPageReportPreviewRequestValidator()
    {
        RuleFor(x => x.ReportId).NotEmpty();
    }
}

using FluentValidation;
using SpocOrbit.Platform.Application.Models.OnPageReports;

namespace SpocOrbit.Platform.Application.Queries.DownloadOnPageReportFile;

public class DownloadOnPageReportFileRequestValidator : AbstractValidator<DownloadOnPageReportFileRequest>
{
    public DownloadOnPageReportFileRequestValidator()
    {
        RuleFor(x => x.ReportId).NotEmpty();
    }
}

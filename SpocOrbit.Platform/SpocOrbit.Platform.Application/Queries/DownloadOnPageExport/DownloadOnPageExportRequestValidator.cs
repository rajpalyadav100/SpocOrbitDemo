using FluentValidation;
using SpocOrbit.Platform.Application.Models.OnPageReports;

namespace SpocOrbit.Platform.Application.Queries.DownloadOnPageExport;

public class DownloadOnPageExportRequestValidator : AbstractValidator<DownloadOnPageExportRequest>
{
    public DownloadOnPageExportRequestValidator()
    {
        RuleFor(x => x.ExportId).NotEmpty();
    }
}

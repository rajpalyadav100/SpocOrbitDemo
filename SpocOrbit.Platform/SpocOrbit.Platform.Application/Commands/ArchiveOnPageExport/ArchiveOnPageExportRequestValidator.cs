using FluentValidation;
using SpocOrbit.Platform.Application.Models.OnPageReports;

namespace SpocOrbit.Platform.Application.Commands.ArchiveOnPageExport;

public class ArchiveOnPageExportRequestValidator : AbstractValidator<ArchiveOnPageExportRequest>
{
    public ArchiveOnPageExportRequestValidator()
    {
        RuleFor(x => x.ExportId).NotEmpty();
    }
}

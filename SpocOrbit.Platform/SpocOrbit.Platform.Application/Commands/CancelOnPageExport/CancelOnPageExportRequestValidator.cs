using FluentValidation;
using SpocOrbit.Platform.Application.Models.OnPageReports;

namespace SpocOrbit.Platform.Application.Commands.CancelOnPageExport;

public class CancelOnPageExportRequestValidator : AbstractValidator<CancelOnPageExportRequest>
{
    public CancelOnPageExportRequestValidator()
    {
        RuleFor(x => x.ExportId).NotEmpty();
    }
}

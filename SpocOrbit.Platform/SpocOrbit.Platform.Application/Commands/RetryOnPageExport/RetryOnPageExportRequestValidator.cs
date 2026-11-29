using FluentValidation;
using SpocOrbit.Platform.Application.Models.OnPageReports;

namespace SpocOrbit.Platform.Application.Commands.RetryOnPageExport;

public class RetryOnPageExportRequestValidator : AbstractValidator<RetryOnPageExportRequest>
{
    public RetryOnPageExportRequestValidator()
    {
        RuleFor(x => x.ExportId).NotEmpty();
    }
}

using FluentValidation;
using SpocOrbit.Platform.Application.Models.OnPageReports;

namespace SpocOrbit.Platform.Application.Queries.GetOnPageExport;

public class GetOnPageExportRequestValidator : AbstractValidator<GetOnPageExportRequest>
{
    public GetOnPageExportRequestValidator()
    {
        RuleFor(x => x.ExportId).NotEmpty();
    }
}

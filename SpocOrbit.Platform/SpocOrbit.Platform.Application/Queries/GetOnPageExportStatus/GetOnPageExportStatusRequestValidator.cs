using FluentValidation;
using SpocOrbit.Platform.Application.Models.OnPageReports;

namespace SpocOrbit.Platform.Application.Queries.GetOnPageExportStatus;

public class GetOnPageExportStatusRequestValidator : AbstractValidator<GetOnPageExportStatusRequest>
{
    public GetOnPageExportStatusRequestValidator()
    {
        RuleFor(x => x.ExportId).NotEmpty();
    }
}

using FluentValidation;
using SpocOrbit.Platform.Application.Models.OnPageReports;

namespace SpocOrbit.Platform.Application.Commands.RequestOnPageExport;

public class RequestOnPageExportRequestValidator : AbstractValidator<RequestOnPageExportRequest>
{
    public RequestOnPageExportRequestValidator()
    {
        RuleFor(x => x.ReportId).NotEmpty();
        RuleFor(x => x.Format).Must(f => OnPageReportRules.TryParseFormat(f, out _)).WithMessage("Choose a supported export format (Pdf or Csv).");
        RuleFor(x => x.Dataset).Must(d => string.IsNullOrWhiteSpace(d) || OnPageExportRules.TryParseDataset(d, out _)).WithMessage("Unknown export dataset.");
        RuleFor(x => x.Sections).Must(s => s is null || s.Count <= 20).WithMessage("Too many sections.");
        RuleForEach(x => x.Sections).Must(s => OnPageReportRules.TryParseSection(s, out _)).WithMessage("'{PropertyValue}' is not a supported report section.");
        RuleFor(x => x.IdempotencyKey).MaximumLength(OnPageReportRules.MaxIdempotencyKeyLength);
    }
}

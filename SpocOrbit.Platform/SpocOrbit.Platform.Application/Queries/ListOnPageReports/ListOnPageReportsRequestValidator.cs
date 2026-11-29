using FluentValidation;
using SpocOrbit.Platform.Application.Models.OnPageReports;

namespace SpocOrbit.Platform.Application.Queries.ListOnPageReports;

public class ListOnPageReportsRequestValidator : AbstractValidator<ListOnPageReportsRequest>
{
    public ListOnPageReportsRequestValidator()
    {
        RuleFor(x => x.Page).GreaterThanOrEqualTo(1);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 100);
        RuleFor(x => x.Search).MaximumLength(OnPageReportRules.MaxSearchLength);
        RuleFor(x => x.Status).Must(v => string.IsNullOrWhiteSpace(v) || v.Equals("All", StringComparison.OrdinalIgnoreCase)
            || OnPageReportRules.Statuses.Contains(v, StringComparer.OrdinalIgnoreCase)).WithMessage("Unknown status.");
        RuleFor(x => x.ReportType).Must(v => string.IsNullOrWhiteSpace(v) || v.Equals("All", StringComparison.OrdinalIgnoreCase)
            || OnPageReportRules.TryParseType(v, out _)).WithMessage("Unknown report type.");
        RuleFor(x => x.SortBy).Must(v => string.IsNullOrWhiteSpace(v) || OnPageReportRules.SortFields.Contains(v, StringComparer.Ordinal)).WithMessage("Unknown sort field.");
        RuleFor(x => x.SortDirection).Must(v => string.IsNullOrWhiteSpace(v) || v.Equals("asc", StringComparison.OrdinalIgnoreCase)
            || v.Equals("desc", StringComparison.OrdinalIgnoreCase)).WithMessage("Sort direction must be asc or desc.");
        RuleFor(x => x).Must(x => x.From is null || x.To is null || x.From < x.To).WithMessage("'From' must be before 'To'.");
    }
}

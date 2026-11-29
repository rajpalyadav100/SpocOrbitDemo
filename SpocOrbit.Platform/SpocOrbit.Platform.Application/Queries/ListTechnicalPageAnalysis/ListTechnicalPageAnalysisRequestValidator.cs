using FluentValidation;
using SpocOrbit.Platform.Application.Models.Technical;

namespace SpocOrbit.Platform.Application.Queries.ListTechnicalPageAnalysis;

public class ListTechnicalPageAnalysisRequestValidator : AbstractValidator<ListTechnicalPageAnalysisRequest>
{
    public ListTechnicalPageAnalysisRequestValidator()
    {
        RuleFor(x => x.WebsiteId).NotEmpty();
        RuleFor(x => x.CrawlJobId).NotEmpty();
        RuleFor(x => x.Kind).Must(k => TechnicalAnalysisKinds.All.Contains(k, StringComparer.OrdinalIgnoreCase))
            .WithMessage("Kind must be indexability, canonicals, redirects, robots or response-headers.");
        RuleFor(x => x.Page).GreaterThanOrEqualTo(1);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 100);
        RuleFor(x => x.Search).MaximumLength(200);
        RuleFor(x => x.Status).MaximumLength(50);
        RuleFor(x => x.SortBy).Must(v => string.IsNullOrWhiteSpace(v) || v.Equals("url", StringComparison.OrdinalIgnoreCase))
            .WithMessage("Only url is sortable on this tab.");
        RuleFor(x => x.SortDirection).Must(v => string.IsNullOrWhiteSpace(v) || new[] { "asc", "ascending", "desc", "descending" }.Contains(v, StringComparer.OrdinalIgnoreCase))
            .WithMessage("SortDirection must be ascending or descending.");
    }
}

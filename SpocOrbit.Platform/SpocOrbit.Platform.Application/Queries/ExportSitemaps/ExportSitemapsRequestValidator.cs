using FluentValidation;
using SpocOrbit.Platform.Application.Models.Sitemap;

namespace SpocOrbit.Platform.Application.Queries.ExportSitemaps;

/// <summary>GAP-06: the same rules as ListSitemapIssuesRequestValidator (issues) and ListSitemapUrlsRequestValidator (urls), without paging.</summary>
public class ExportSitemapsRequestValidator : AbstractValidator<ExportSitemapsRequest>
{
    public ExportSitemapsRequestValidator()
    {
        RuleFor(x => x.WebsiteId).NotEmpty();
        RuleFor(x => x.CrawlJobId).NotEmpty();
        RuleFor(x => x.Scope).Must(v => v is not null && SitemapExportScopes.All.Contains(v, StringComparer.OrdinalIgnoreCase))
            .WithMessage("Scope must be issues or urls.");
        RuleFor(x => x.Search).MaximumLength(200);
        RuleFor(x => x.SortDirection).Must(v => SitemapValidation.IsEmptyOrOneOf(v, SitemapValidation.SortDirections)).WithMessage("SortDirection must be ascending or descending.");

        When(x => IsUrls(x.Scope), () =>
        {
            RuleFor(x => x.SitemapId).NotNull().WithMessage("sitemapId is required for the urls export.");
            RuleFor(x => x.SitemapId).NotEqual(Guid.Empty).When(x => x.SitemapId.HasValue);
            RuleFor(x => x.Status).Must(v => SitemapValidation.IsAllOrOneOf(v, "Valid", "Warning", "Invalid")).WithMessage("Status must be All, Valid, Warning or Invalid.");
            RuleFor(x => x.Indexability).Must(v => SitemapValidation.IsAllOrOneOf(v, SitemapValidation.Indexabilities)).WithMessage("Indexability must be All, Indexable, Noindex or Unknown.");
            RuleFor(x => x.CanonicalStatus).Must(v => SitemapValidation.IsAllOrOneOf(v, SitemapValidation.CanonicalStatuses)).WithMessage("CanonicalStatus must be All, Match, Conflict or Unavailable.");
            RuleFor(x => x.SortBy).Must(v => SitemapValidation.IsEmptyOrOneOf(v, SitemapValidation.UrlSortFields)).WithMessage("Unsupported sort field.");
        }).Otherwise(() =>
        {
            RuleFor(x => x.Severity).Must(v => SitemapValidation.IsAllOrOneOf(v, SitemapValidation.Severities)).WithMessage("Severity must be All, Error, Warning or Info.");
            RuleFor(x => x.RuleCode).Must(SitemapValidation.IsRuleCode).WithMessage("Rule codes look like SM-001.");
            RuleFor(x => x.SortBy).Must(v => SitemapValidation.IsEmptyOrOneOf(v, SitemapValidation.IssueSortFields)).WithMessage("Unsupported sort field.");
        });
    }

    private static bool IsUrls(string? scope) => string.Equals(scope, SitemapExportScopes.Urls, StringComparison.OrdinalIgnoreCase);
}

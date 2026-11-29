using FluentValidation;
using SpocOrbit.Platform.Application.Seo.Technical;

namespace SpocOrbit.Platform.Application.Queries.ListMetadataIssuePages;

public class ListMetadataIssuePagesRequestValidator : AbstractValidator<ListMetadataIssuePagesRequest>
{
    public ListMetadataIssuePagesRequestValidator()
    {
        RuleFor(x => x.WebsiteId).NotEmpty();
        RuleFor(x => x.AuditId).NotEmpty();
        RuleFor(x => x.IssueId).NotEmpty();
        RuleFor(x => x.Page).GreaterThanOrEqualTo(1);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 100);
        RuleFor(x => x.Search).MaximumLength(200);
        RuleFor(x => x.Indexability).Must(v => string.IsNullOrWhiteSpace(v) || v.Equals("All", StringComparison.OrdinalIgnoreCase)
                || TechnicalAnalysis.IndexabilityKeys.Append("Unknown").Contains(v, StringComparer.OrdinalIgnoreCase))
            .WithMessage("Unsupported indexability value.");
    }
}

using FluentValidation;
using SpocOrbit.Platform.Application.Models.LinksImages;

namespace SpocOrbit.Platform.Application.Queries.ListLinksImagesIssues;

public class ListLinksImagesIssuesRequestValidator : AbstractValidator<ListLinksImagesIssuesRequest>
{
    public ListLinksImagesIssuesRequestValidator()
    {
        RuleFor(x => x.WebsiteId).NotEmpty();
        RuleFor(x => x.AuditId).NotEmpty();
        RuleFor(x => x.Page).GreaterThanOrEqualTo(1);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 100);
        RuleFor(x => x.Search).MaximumLength(200);
        RuleFor(x => x.Category).MaximumLength(100);
        RuleFor(x => x.Type).Must(v => LinksImagesValidation.IsAllOrOneOf(v, "Link", "Image")).WithMessage("Type must be All, Link or Image.");
        RuleFor(x => x.Severity).Must(v => LinksImagesValidation.IsAllOrOneOf(v, LinksImagesValidation.Severities)).WithMessage("Severity must be All, Error, Warning or Info.");
        RuleFor(x => x.Status).Must(v => LinksImagesValidation.IsAllOrOneOf(v, LinksImagesValidation.IssueStatuses)).WithMessage("Status must be All, Open, InReview, Accepted, Ignored, Resolved, IgnoredThisRun or Fixed."); // GAP-18
        RuleFor(x => x.RuleCode).Must(LinksImagesValidation.IsRuleCode).WithMessage("Rule codes look like LINK-001 or IMG-001.");
        RuleFor(x => x.SortBy).Must(v => LinksImagesValidation.IsEmptyOrOneOf(v, LinksImagesValidation.IssueSortFields)).WithMessage("Unsupported sort field.");
        RuleFor(x => x.SortDirection).Must(v => LinksImagesValidation.IsEmptyOrOneOf(v, LinksImagesValidation.SortDirections))
            .WithMessage("SortDirection must be ascending or descending.");
    }
}

using FluentValidation;
using SpocOrbit.Platform.Application.Models.StructuredData;

namespace SpocOrbit.Platform.Application.Queries.ListStructuredDataIssues;

public class ListStructuredDataIssuesRequestValidator : AbstractValidator<ListStructuredDataIssuesRequest>
{
    public ListStructuredDataIssuesRequestValidator()
    {
        RuleFor(x => x.WebsiteId).NotEmpty();
        RuleFor(x => x.AuditId).NotEmpty();
        RuleFor(x => x.Page).GreaterThanOrEqualTo(1);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 100);
        RuleFor(x => x.Search).MaximumLength(200);
        RuleFor(x => x.SchemaType).MaximumLength(100);
        RuleFor(x => x.PageUrl).MaximumLength(2048);
        RuleFor(x => x.Severity).Must(v => StructuredDataValidation.IsAllOrOneOf(v, StructuredDataValidation.Severities)).WithMessage("Severity must be All, Error, Warning or Info.");
        RuleFor(x => x.Status).Must(v => StructuredDataValidation.IsAllOrOneOf(v, StructuredDataValidation.IssueStatuses)).WithMessage("Status must be All, Open, InReview, Accepted, Ignored, Resolved, IgnoredThisRun or Fixed."); // GAP-18
        RuleFor(x => x.RuleCode).Must(StructuredDataValidation.IsRuleCode).WithMessage("Rule codes look like SD-001.");
        RuleFor(x => x.SortBy).Must(v => StructuredDataValidation.IsEmptyOrOneOf(v, StructuredDataValidation.IssueSortFields)).WithMessage("Unsupported sort field.");
        RuleFor(x => x.SortDirection).Must(v => StructuredDataValidation.IsEmptyOrOneOf(v, StructuredDataValidation.SortDirections)).WithMessage("SortDirection must be ascending or descending.");
    }
}

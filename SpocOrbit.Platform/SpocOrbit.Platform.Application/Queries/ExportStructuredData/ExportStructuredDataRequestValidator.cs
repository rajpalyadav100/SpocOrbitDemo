using FluentValidation;
using SpocOrbit.Platform.Application.Models.StructuredData;

namespace SpocOrbit.Platform.Application.Queries.ExportStructuredData;

/// <summary>GAP-07: the same rules as ListStructuredDataIssuesRequestValidator (issues) and ListStructuredDataEntitiesRequestValidator (entities), without paging.</summary>
public class ExportStructuredDataRequestValidator : AbstractValidator<ExportStructuredDataRequest>
{
    public ExportStructuredDataRequestValidator()
    {
        RuleFor(x => x.WebsiteId).NotEmpty();
        RuleFor(x => x.AuditId).NotEmpty();
        RuleFor(x => x.Scope).Must(v => v is not null && StructuredDataExportScopes.All.Contains(v, StringComparer.OrdinalIgnoreCase))
            .WithMessage("Scope must be issues or entities.");
        RuleFor(x => x.Search).MaximumLength(200);
        RuleFor(x => x.SchemaType).MaximumLength(100);
        RuleFor(x => x.SortDirection).Must(v => StructuredDataValidation.IsEmptyOrOneOf(v, StructuredDataValidation.SortDirections)).WithMessage("SortDirection must be ascending or descending.");

        When(x => IsIssues(x.Scope), () =>
        {
            RuleFor(x => x.PageUrl).MaximumLength(2048);
            RuleFor(x => x.Severity).Must(v => StructuredDataValidation.IsAllOrOneOf(v, StructuredDataValidation.Severities)).WithMessage("Severity must be All, Error, Warning or Info.");
            RuleFor(x => x.Status).Must(v => StructuredDataValidation.IsAllOrOneOf(v, StructuredDataValidation.IssueStatuses)).WithMessage("Status must be All, Open, InReview, Accepted, Ignored, Resolved, IgnoredThisRun or Fixed."); // GAP-18
            RuleFor(x => x.RuleCode).Must(StructuredDataValidation.IsRuleCode).WithMessage("Rule codes look like SD-001.");
            RuleFor(x => x.SortBy).Must(v => StructuredDataValidation.IsEmptyOrOneOf(v, StructuredDataValidation.IssueSortFields)).WithMessage("Unsupported sort field.");
        }).Otherwise(() =>
        {
            RuleFor(x => x.Format).Must(v => StructuredDataValidation.IsAllOrOneOf(v, StructuredDataValidation.Formats)).WithMessage("Format must be All, JsonLd or Microdata.");
            RuleFor(x => x.ParsingStatus).Must(v => StructuredDataValidation.IsAllOrOneOf(v, StructuredDataValidation.ParsingStatuses)).WithMessage("ParsingStatus must be All, Valid, Unsupported, Invalid or Failed.");
            RuleFor(x => x.ValidationStatus).Must(v => StructuredDataValidation.IsAllOrOneOf(v, StructuredDataValidation.ValidationStatuses)).WithMessage("ValidationStatus must be All, Valid, NotValidated, Warning or Invalid.");
            RuleFor(x => x.SortBy).Must(v => StructuredDataValidation.IsEmptyOrOneOf(v, StructuredDataValidation.EntitySortFields)).WithMessage("Unsupported sort field.");
        });
    }

    private static bool IsIssues(string? scope) => string.Equals(scope, StructuredDataExportScopes.Issues, StringComparison.OrdinalIgnoreCase);
}

using FluentValidation;
using SpocOrbit.Platform.Application.Models.StructuredData;

namespace SpocOrbit.Platform.Application.Queries.ListStructuredDataPages;

public class ListStructuredDataPagesRequestValidator : AbstractValidator<ListStructuredDataPagesRequest>
{
    public ListStructuredDataPagesRequestValidator()
    {
        RuleFor(x => x.WebsiteId).NotEmpty();
        RuleFor(x => x.AuditId).NotEmpty();
        RuleFor(x => x.Page).GreaterThanOrEqualTo(1);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 100);
        RuleFor(x => x.Search).MaximumLength(200);
        RuleFor(x => x.SchemaType).MaximumLength(100);
        RuleFor(x => x.ParsingStatus).Must(v => StructuredDataValidation.IsAllOrOneOf(v, StructuredDataValidation.ParsingStatuses)).WithMessage("ParsingStatus must be All, Valid, Unsupported, Invalid or Failed.");
        RuleFor(x => x.ValidationStatus).Must(v => StructuredDataValidation.IsAllOrOneOf(v, StructuredDataValidation.ValidationStatuses)).WithMessage("ValidationStatus must be All, Valid, NotValidated, Warning or Invalid.");
        RuleFor(x => x.SortBy).Must(v => StructuredDataValidation.IsEmptyOrOneOf(v, StructuredDataValidation.PageSortFields)).WithMessage("Unsupported sort field.");
        RuleFor(x => x.SortDirection).Must(v => StructuredDataValidation.IsEmptyOrOneOf(v, StructuredDataValidation.SortDirections)).WithMessage("SortDirection must be ascending or descending.");
    }
}

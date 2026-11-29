using FluentValidation;
using SpocOrbit.Platform.Application.Models.LinksImages;

namespace SpocOrbit.Platform.Application.Queries.ListLinksImagesImages;

public class ListLinksImagesImagesRequestValidator : AbstractValidator<ListLinksImagesImagesRequest>
{
    public ListLinksImagesImagesRequestValidator()
    {
        RuleFor(x => x.WebsiteId).NotEmpty();
        RuleFor(x => x.AuditId).NotEmpty();
        RuleFor(x => x.Page).GreaterThanOrEqualTo(1);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 100);
        RuleFor(x => x.Search).MaximumLength(200);
        RuleFor(x => x.Format).MaximumLength(20);
        RuleFor(x => x.MinBytes).GreaterThanOrEqualTo(0).When(x => x.MinBytes.HasValue);
        RuleFor(x => x.MaxBytes).GreaterThanOrEqualTo(0).When(x => x.MaxBytes.HasValue);
        RuleFor(x => x).Must(x => !x.MinBytes.HasValue || !x.MaxBytes.HasValue || x.MinBytes <= x.MaxBytes).WithMessage("MinBytes must not exceed MaxBytes.");
        RuleFor(x => x.AltStatus).Must(v => LinksImagesValidation.IsAllOrOneOf(v, "Missing", "Empty", "Present")).WithMessage("AltStatus must be All, Missing, Empty or Present.");
        RuleFor(x => x.ValidationStatus).Must(v => LinksImagesValidation.IsAllOrOneOf(v, "NotChecked", "Available", "Broken", "Skipped", "Failed"))
            .WithMessage("Unsupported validation status.");
        RuleFor(x => x.Issue).Must(v => LinksImagesValidation.IsAllOrOneOf(v, "MissingAlt", "LargePayload", "MissingDimensions", "Broken"))
            .WithMessage("Issue must be All, MissingAlt, LargePayload, MissingDimensions or Broken.");
        RuleFor(x => x.SortBy).Must(v => LinksImagesValidation.IsEmptyOrOneOf(v, LinksImagesValidation.ImageSortFields)).WithMessage("Unsupported sort field.");
        RuleFor(x => x.SortDirection).Must(v => LinksImagesValidation.IsEmptyOrOneOf(v, LinksImagesValidation.SortDirections))
            .WithMessage("SortDirection must be ascending or descending.");
    }
}

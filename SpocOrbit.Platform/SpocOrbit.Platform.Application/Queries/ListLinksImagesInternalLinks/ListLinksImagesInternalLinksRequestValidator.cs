using FluentValidation;
using SpocOrbit.Platform.Application.Models.LinksImages;

namespace SpocOrbit.Platform.Application.Queries.ListLinksImagesInternalLinks;

public class ListLinksImagesInternalLinksRequestValidator : AbstractValidator<ListLinksImagesInternalLinksRequest>
{
    public ListLinksImagesInternalLinksRequestValidator()
    {
        RuleFor(x => x.WebsiteId).NotEmpty();
        RuleFor(x => x.AuditId).NotEmpty();
        RuleFor(x => x.Page).GreaterThanOrEqualTo(1);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 100);
        RuleFor(x => x.Search).MaximumLength(200);
        RuleFor(x => x.LinkType).Must(v => LinksImagesValidation.IsAllOrOneOf(v, "Internal", "External")).WithMessage("LinkType must be All, Internal or External.");
        RuleFor(x => x.Status).Must(LinksImagesValidation.IsLinkStatus).WithMessage("Status must be All, NotChecked, 2xx-5xx or an HTTP status code.");
        RuleFor(x => x.SortBy).Must(v => LinksImagesValidation.IsEmptyOrOneOf(v, LinksImagesValidation.LinkSortFields)).WithMessage("Unsupported sort field.");
        RuleFor(x => x.SortDirection).Must(v => LinksImagesValidation.IsEmptyOrOneOf(v, LinksImagesValidation.SortDirections))
            .WithMessage("SortDirection must be ascending or descending.");
    }
}

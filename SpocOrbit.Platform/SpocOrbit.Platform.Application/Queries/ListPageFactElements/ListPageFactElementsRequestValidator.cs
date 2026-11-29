using FluentValidation;

namespace SpocOrbit.Platform.Application.Queries.ListPageFactElements;

public class ListPageFactElementsRequestValidator : AbstractValidator<ListPageFactElementsRequest>
{
    public ListPageFactElementsRequestValidator()
    {
        RuleFor(x => x.WebsiteId).NotEmpty();
        RuleFor(x => x.AuditId).NotEmpty();
        RuleFor(x => x.Page).GreaterThanOrEqualTo(1);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 100);
        RuleFor(x => x.Search).MaximumLength(200);
        RuleFor(x => x.Type).Must(v => new[] { "headings", "images", "links", "structuredData", "response" }.Contains(v, StringComparer.OrdinalIgnoreCase))
            .WithMessage("Type must be headings, images, links, structuredData or response.");
    }
}

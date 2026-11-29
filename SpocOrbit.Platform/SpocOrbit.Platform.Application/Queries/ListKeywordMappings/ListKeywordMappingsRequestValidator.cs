using FluentValidation;

namespace SpocOrbit.Platform.Application.Queries.ListKeywordMappings;

public class ListKeywordMappingsRequestValidator : AbstractValidator<ListKeywordMappingsRequest>
{
    public ListKeywordMappingsRequestValidator()
    {
        RuleFor(x => x.WebsiteId).NotEmpty();
        RuleFor(x => x.Page).GreaterThanOrEqualTo(1);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 100);
        RuleFor(x => x.Search).MaximumLength(200);
        RuleFor(x => x.Status).Must(v => string.IsNullOrWhiteSpace(v) || new[] { "All", "Active", "Archived" }.Contains(v, StringComparer.OrdinalIgnoreCase)).WithMessage("Status must be All, Active or Archived.");
        RuleFor(x => x.Intent).Must(v => string.IsNullOrWhiteSpace(v) || new[] { "All", "Informational", "Commercial", "Transactional", "Navigational" }.Contains(v, StringComparer.OrdinalIgnoreCase)).WithMessage("Intent must be All, Informational, Commercial, Transactional or Navigational.");
    }
}

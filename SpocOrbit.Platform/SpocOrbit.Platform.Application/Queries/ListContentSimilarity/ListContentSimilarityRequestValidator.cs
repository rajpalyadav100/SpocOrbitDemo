using FluentValidation;

namespace SpocOrbit.Platform.Application.Queries.ListContentSimilarity;

public class ListContentSimilarityRequestValidator : AbstractValidator<ListContentSimilarityRequest>
{
    public ListContentSimilarityRequestValidator()
    {
        RuleFor(x => x.WebsiteId).NotEmpty();
        RuleFor(x => x.AuditId).NotEmpty();
        RuleFor(x => x.Page).GreaterThanOrEqualTo(1);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 100);
        RuleFor(x => x.Search).MaximumLength(200);
        RuleFor(x => x.MinScore).InclusiveBetween(0.0, 1.0).When(x => x.MinScore.HasValue);
        RuleFor(x => x.Kind).Must(v => IsAllOrOneOf(v, "Identical", "Near")).WithMessage("Kind must be All, Identical or Near.");
    }

    private static bool IsAllOrOneOf(string? value, params string[] allowed) =>
        string.IsNullOrWhiteSpace(value) || value.Equals("All", StringComparison.OrdinalIgnoreCase)
        || allowed.Contains(value, StringComparer.OrdinalIgnoreCase);
}

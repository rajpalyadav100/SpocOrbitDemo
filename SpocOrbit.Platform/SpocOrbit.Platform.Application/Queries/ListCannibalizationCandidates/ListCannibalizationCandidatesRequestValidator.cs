using FluentValidation;

namespace SpocOrbit.Platform.Application.Queries.ListCannibalizationCandidates;

public class ListCannibalizationCandidatesRequestValidator : AbstractValidator<ListCannibalizationCandidatesRequest>
{
    public ListCannibalizationCandidatesRequestValidator()
    {
        RuleFor(x => x.WebsiteId).NotEmpty();
        RuleFor(x => x.AuditId).NotEmpty().When(x => x.AuditId.HasValue);
        RuleFor(x => x.Page).GreaterThanOrEqualTo(1);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 100);
        RuleFor(x => x.Search).MaximumLength(200);
        RuleFor(x => x.Status).Must(v => string.IsNullOrWhiteSpace(v) || new[] { "All", "Open", "InReview", "Accepted", "Dismissed", "Resolved" }.Contains(v, StringComparer.OrdinalIgnoreCase)).WithMessage("Status must be All, Open, InReview, Accepted, Dismissed or Resolved.");
        RuleFor(x => x.Intent).Must(v => string.IsNullOrWhiteSpace(v) || new[] { "All", "Informational", "Commercial", "Transactional", "Navigational" }.Contains(v, StringComparer.OrdinalIgnoreCase)).WithMessage("Intent must be All, Informational, Commercial, Transactional or Navigational.");
        RuleFor(x => x.Impact).Must(v => string.IsNullOrWhiteSpace(v) || new[] { "All", "Low", "Medium", "High" }.Contains(v, StringComparer.OrdinalIgnoreCase)).WithMessage("Impact must be All, Low, Medium or High.");
        RuleFor(x => x.MinSimilarity).InclusiveBetween(0.0, 1.0).When(x => x.MinSimilarity.HasValue);
        RuleFor(x => x.MaxSimilarity).InclusiveBetween(0.0, 1.0).When(x => x.MaxSimilarity.HasValue);
        RuleFor(x => x).Must(x => !x.MinSimilarity.HasValue || !x.MaxSimilarity.HasValue || x.MinSimilarity <= x.MaxSimilarity).WithMessage("MinSimilarity must not exceed MaxSimilarity.");
        RuleFor(x => x.SortBy).Must(v => string.IsNullOrWhiteSpace(v) || new[] { "keyword", "similarity", "impact", "status", "lastDetected" }.Contains(v, StringComparer.OrdinalIgnoreCase)).WithMessage("SortBy must be keyword, similarity, impact, status or lastDetected.");
        RuleFor(x => x.SortDirection).Must(v => string.IsNullOrWhiteSpace(v) || v.Equals("asc", StringComparison.OrdinalIgnoreCase) || v.Equals("desc", StringComparison.OrdinalIgnoreCase)).WithMessage("SortDirection must be asc or desc.");
    }
}

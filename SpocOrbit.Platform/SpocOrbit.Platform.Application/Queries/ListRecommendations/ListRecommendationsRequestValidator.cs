using FluentValidation;

namespace SpocOrbit.Platform.Application.Queries.ListRecommendations;

public class ListRecommendationsRequestValidator : AbstractValidator<ListRecommendationsRequest>
{
    public ListRecommendationsRequestValidator()
    {
        RuleFor(x => x.WebsiteId).NotEmpty();
        RuleFor(x => x.Search).MaximumLength(200);
        RuleFor(x => x.Tag).MaximumLength(40); // GAP-31: same cap as a saved tag
        RuleFor(x => x.Type).Must(v => string.IsNullOrWhiteSpace(v) || new[] { "All", "TitleMeta", "HeadingOutline", "ContentBrief", "FaqIdeas", "InternalLinks", "Other" }.Contains(v, StringComparer.OrdinalIgnoreCase)).WithMessage("Type must be one of the allowed values.");
        RuleFor(x => x.Priority).Must(v => string.IsNullOrWhiteSpace(v) || new[] { "All", "Low", "Medium", "High" }.Contains(v, StringComparer.OrdinalIgnoreCase)).WithMessage("Priority must be one of the allowed values.");
        RuleFor(x => x.Status).Must(v => string.IsNullOrWhiteSpace(v) || new[] { "All", "Pending", "InReview", "Approved", "Dismissed", "Completed" }.Contains(v, StringComparer.OrdinalIgnoreCase)).WithMessage("Status must be one of the allowed values.");
        RuleFor(x => x.Source).Must(v => string.IsNullOrWhiteSpace(v) || new[] { "All", "Rule", "Ai", "RuleAndAi", "Manual" }.Contains(v, StringComparer.OrdinalIgnoreCase)).WithMessage("Source must be one of the allowed values.");
        RuleFor(x => x).Must(x => !x.DateFrom.HasValue || !x.DateTo.HasValue || x.DateFrom <= x.DateTo).WithMessage("DateFrom must not be after DateTo.");
        RuleFor(x => x.PageNumber).GreaterThanOrEqualTo(1);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 100);
        RuleFor(x => x.SortBy).Must(v => string.IsNullOrWhiteSpace(v) || new[] { "priority", "createdAt", "updatedAt", "status" }.Contains(v, StringComparer.OrdinalIgnoreCase)).WithMessage("SortBy must be priority, createdAt, updatedAt or status.");
        RuleFor(x => x.SortDirection).Must(v => string.IsNullOrWhiteSpace(v) || v.Equals("asc", StringComparison.OrdinalIgnoreCase) || v.Equals("desc", StringComparison.OrdinalIgnoreCase)).WithMessage("SortDirection must be asc or desc.");
    }
}

using FluentValidation;
using SpocOrbit.Platform.Application.Models.Performance;

namespace SpocOrbit.Platform.Application.Queries.ListPerformanceRecommendations;

public class ListPerformanceRecommendationsRequestValidator : AbstractValidator<ListPerformanceRecommendationsRequest>
{
    public ListPerformanceRecommendationsRequestValidator()
    {
        RuleFor(x => x.WebsiteId).NotEmpty();
        RuleFor(x => x.Page).GreaterThanOrEqualTo(1);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 100);
        RuleFor(x => x.Search).MaximumLength(200);
        RuleFor(x => x.Category).Must(v => PerformanceValidation.IsAllOrOneOf(v, PerformanceValidation.Categories)).WithMessage("Unsupported category.");
        RuleFor(x => x.Priority).Must(v => PerformanceValidation.IsAllOrOneOf(v, PerformanceValidation.Priorities)).WithMessage("Priority must be All, Low, Medium or High.");
        RuleFor(x => x.Status).Must(v => PerformanceValidation.IsAllOrOneOf(v, PerformanceValidation.RecommendationStatuses)).WithMessage("Unsupported status.");
        RuleFor(x => x.Metric).Must(PerformanceValidation.IsMetric).WithMessage("Unsupported metric.");
        RuleFor(x => x.Source).Must(v => PerformanceValidation.IsAllOrOneOf(v, PerformanceValidation.RecommendationSources)).WithMessage("Source must be All, Rule or Ai.");
    }
}

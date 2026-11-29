using FluentValidation;

namespace SpocOrbit.Platform.Application.Commands.UpdateRecommendationSettings;

public class UpdateRecommendationSettingsRequestValidator : AbstractValidator<UpdateRecommendationSettingsRequest>
{
    public UpdateRecommendationSettingsRequestValidator()
    {
        RuleFor(x => x.WebsiteId).NotEmpty();
        RuleFor(x => x.DefaultStatus).Must(v => new[] { "Pending", "InReview" }.Contains(v, StringComparer.OrdinalIgnoreCase)).WithMessage("DefaultStatus must be one of the allowed values.");
        RuleFor(x => x.DefaultPriority).Must(v => new[] { "Low", "Medium", "High" }.Contains(v, StringComparer.OrdinalIgnoreCase)).WithMessage("DefaultPriority must be one of the allowed values.");
        RuleFor(x => x.Temperature).InclusiveBetween(0m, 1m);
        RuleFor(x => x.MaxAiPerDay).GreaterThanOrEqualTo(0);
        RuleFor(x => x.AllowedModels).Must(v => v is null || (v.Count <= 10 && v.All(m => !string.IsNullOrWhiteSpace(m) && m.Length <= 100))).WithMessage("At most 10 models are allowed.");
    }
}

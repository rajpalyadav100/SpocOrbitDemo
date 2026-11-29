using FluentValidation;

namespace SpocOrbit.Platform.Application.Commands.ReviewRecommendation;

public class ReviewRecommendationRequestValidator : AbstractValidator<ReviewRecommendationRequest>
{
    public ReviewRecommendationRequestValidator()
    {
        RuleFor(x => x.WebsiteId).NotEmpty();
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.Status).Must(v => string.IsNullOrWhiteSpace(v) || new[] { "Pending", "InReview" }.Contains(v, StringComparer.OrdinalIgnoreCase)).WithMessage("Status must be one of the allowed values.");
    }
}

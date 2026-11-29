using FluentValidation;

namespace SpocOrbit.Platform.Application.Commands.GenerateRuleRecommendations;

public class GenerateRuleRecommendationsRequestValidator : AbstractValidator<GenerateRuleRecommendationsRequest>
{
    public GenerateRuleRecommendationsRequestValidator()
    {
        RuleFor(x => x.WebsiteId).NotEmpty();
        RuleFor(x => x.AuditId).NotEmpty();
        RuleFor(x => x.IdempotencyKey).MaximumLength(100); // GAP-31
    }
}

using FluentValidation;

namespace SpocOrbit.Platform.Application.Commands.BulkRecommendationActions;

public class BulkRecommendationActionsRequestValidator : AbstractValidator<BulkRecommendationActionsRequest>
{
    public BulkRecommendationActionsRequestValidator()
    {
        RuleFor(x => x.WebsiteId).NotEmpty();
        RuleFor(x => x.Action).Must(v => new[] { "approve", "dismiss", "changePriority", "changeStatus" }.Contains(v, StringComparer.OrdinalIgnoreCase)).WithMessage("Action must be approve, dismiss, changePriority or changeStatus.");
        RuleFor(x => x.Ids).Must(v => v is { Count: >= 1 and <= 100 }).WithMessage("Select between 1 and 100 recommendations.");
        RuleFor(x => x.Priority).NotEmpty().When(x => string.Equals(x.Action, "changePriority", StringComparison.OrdinalIgnoreCase));
        RuleFor(x => x.Status).NotEmpty().When(x => string.Equals(x.Action, "changeStatus", StringComparison.OrdinalIgnoreCase));
        RuleFor(x => x.Priority).Must(v => string.IsNullOrWhiteSpace(v) || new[] { "Low", "Medium", "High" }.Contains(v, StringComparer.OrdinalIgnoreCase)).WithMessage("Priority must be one of the allowed values.");
        RuleFor(x => x.Status).Must(v => string.IsNullOrWhiteSpace(v) || new[] { "Pending", "InReview", "Approved", "Dismissed", "Completed" }.Contains(v, StringComparer.OrdinalIgnoreCase)).WithMessage("Status must be one of the allowed values.");
        RuleFor(x => x.IdempotencyKey).MaximumLength(100); // GAP-31
    }
}

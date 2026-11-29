using FluentValidation;

namespace SpocOrbit.Platform.Application.Commands.UpdateRecommendation;

public class UpdateRecommendationRequestValidator : AbstractValidator<UpdateRecommendationRequest>
{
    public UpdateRecommendationRequestValidator()
    {
        RuleFor(x => x.WebsiteId).NotEmpty();
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.Type).Must(v => string.IsNullOrWhiteSpace(v) || new[] { "TitleMeta", "HeadingOutline", "ContentBrief", "FaqIdeas", "InternalLinks", "Other" }.Contains(v, StringComparer.OrdinalIgnoreCase)).WithMessage("Type must be one of the allowed values.");
        RuleFor(x => x.Priority).Must(v => string.IsNullOrWhiteSpace(v) || new[] { "Low", "Medium", "High" }.Contains(v, StringComparer.OrdinalIgnoreCase)).WithMessage("Priority must be one of the allowed values.");
        RuleFor(x => x.Title).NotEmpty().MaximumLength(500);
        RuleFor(x => x.Notes).MaximumLength(4000);
        RuleFor(x => x.Tags).Must(v => v is null || (v.Count <= 20 && v.All(t => !string.IsNullOrWhiteSpace(t) && t.Length <= 40))).WithMessage("At most 20 tags of up to 40 characters are allowed.");
        RuleFor(x => x.EvidenceIds).Must(v => v is null || v.Count <= 50).WithMessage("At most 50 linked findings are allowed.");
        RuleFor(x => x.IssueIds).Must(v => v is null || v.Count <= 50).WithMessage("At most 50 linked findings are allowed.");
        RuleFor(x => x.Status).Must(v => string.IsNullOrWhiteSpace(v) || new[] { "Pending", "InReview", "Approved", "Dismissed", "Completed" }.Contains(v, StringComparer.OrdinalIgnoreCase)).WithMessage("Status must be one of the allowed values.");
    }
}

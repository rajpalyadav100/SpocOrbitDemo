using FluentValidation;

namespace SpocOrbit.Platform.Application.Commands.GenerateAiSuggestion;

public class GenerateAiSuggestionRequestValidator : AbstractValidator<GenerateAiSuggestionRequest>
{
    public GenerateAiSuggestionRequestValidator()
    {
        RuleFor(x => x.WebsiteId).NotEmpty();
        RuleFor(x => x.PageUrl).NotEmpty().MaximumLength(2048);
        RuleFor(x => x.Type).Must(v => new[] { "TitleMeta", "HeadingOutline", "ContentBrief", "FaqIdeas", "InternalLinks", "CustomPrompt" }.Contains(v, StringComparer.OrdinalIgnoreCase)).WithMessage("Type must be one of the allowed values.");
        RuleFor(x => x.Keywords).Must(v => v is null || (v.Count <= 10 && v.All(k => !string.IsNullOrWhiteSpace(k) && k.Length <= 60))).WithMessage("At most 10 keywords of up to 60 characters are allowed.");
        RuleFor(x => x.Context).MaximumLength(4000);
        RuleFor(x => x.Prompt).MaximumLength(1000);
        RuleFor(x => x.Prompt).NotEmpty().When(x => string.Equals(x.Type, "CustomPrompt", StringComparison.OrdinalIgnoreCase)).WithMessage("A custom prompt is required for this generation type.");
        RuleFor(x => x.Tone).Must(v => string.IsNullOrWhiteSpace(v) || new[] { "Professional", "Friendly", "Persuasive", "Neutral" }.Contains(v, StringComparer.OrdinalIgnoreCase)).WithMessage("Tone must be Professional, Friendly, Persuasive or Neutral.");
        RuleFor(x => x.Length).Must(v => string.IsNullOrWhiteSpace(v) || new[] { "Short", "Standard", "Long" }.Contains(v, StringComparer.OrdinalIgnoreCase)).WithMessage("Length must be Short, Standard or Long.");
        RuleFor(x => x.IdempotencyKey).MaximumLength(100);
    }
}

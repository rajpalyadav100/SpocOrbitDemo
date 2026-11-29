using FluentValidation;

namespace SpocOrbit.Platform.Application.Commands.CreateKeywordMapping;

public class CreateKeywordMappingRequestValidator : AbstractValidator<CreateKeywordMappingRequest>
{
    public CreateKeywordMappingRequestValidator()
    {
        RuleFor(x => x.WebsiteId).NotEmpty();
        RuleFor(x => x.PageUrl).NotEmpty().MaximumLength(2048);
        RuleFor(x => x.Keyword).NotEmpty().MaximumLength(200);
        RuleFor(x => x.MappingType).NotEmpty().Must(v => new[] { "Primary", "Secondary" }.Contains(v, StringComparer.OrdinalIgnoreCase)).WithMessage("MappingType must be Primary or Secondary.");
        RuleFor(x => x.Source).Must(v => string.IsNullOrWhiteSpace(v) || new[] { "Manual", "Import", "Suggested" }.Contains(v, StringComparer.OrdinalIgnoreCase)).WithMessage("Source must be Manual, Import or Suggested.");
        RuleFor(x => x.SearchIntent).Must(v => string.IsNullOrWhiteSpace(v) || new[] { "Informational", "Commercial", "Transactional", "Navigational" }.Contains(v, StringComparer.OrdinalIgnoreCase)).WithMessage("SearchIntent must be Informational, Commercial, Transactional or Navigational.");
    }
}

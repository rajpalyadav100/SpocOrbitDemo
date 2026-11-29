using FluentValidation;

namespace SpocOrbit.Platform.Application.Commands.UpdateKeywordMapping;

public class UpdateKeywordMappingRequestValidator : AbstractValidator<UpdateKeywordMappingRequest>
{
    public UpdateKeywordMappingRequestValidator()
    {
        RuleFor(x => x.WebsiteId).NotEmpty();
        RuleFor(x => x.MappingId).NotEmpty();
        RuleFor(x => x.Keyword).MaximumLength(200);
        RuleFor(x => x.MappingType).Must(v => string.IsNullOrWhiteSpace(v) || new[] { "Primary", "Secondary" }.Contains(v, StringComparer.OrdinalIgnoreCase)).WithMessage("MappingType must be Primary or Secondary.");
        RuleFor(x => x.SearchIntent).Must(v => string.IsNullOrEmpty(v) || new[] { "Informational", "Commercial", "Transactional", "Navigational" }.Contains(v, StringComparer.OrdinalIgnoreCase)).WithMessage("SearchIntent must be Informational, Commercial, Transactional or Navigational.");
    }
}

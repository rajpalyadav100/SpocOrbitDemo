using FluentValidation;

namespace SpocOrbit.Platform.Application.Commands.ArchiveKeywordMapping;

public class ArchiveKeywordMappingRequestValidator : AbstractValidator<ArchiveKeywordMappingRequest>
{
    public ArchiveKeywordMappingRequestValidator()
    {
        RuleFor(x => x.WebsiteId).NotEmpty();
        RuleFor(x => x.MappingId).NotEmpty();
    }
}

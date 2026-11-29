using FluentValidation;

namespace SpocOrbit.Platform.Application.Queries.GetKeywordMapping;

public class GetKeywordMappingRequestValidator : AbstractValidator<GetKeywordMappingRequest>
{
    public GetKeywordMappingRequestValidator()
    {
        RuleFor(x => x.WebsiteId).NotEmpty();
        RuleFor(x => x.MappingId).NotEmpty();
    }
}

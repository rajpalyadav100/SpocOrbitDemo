using FluentValidation;

namespace SpocOrbit.Platform.Application.Queries.ListMetadataRecommendations;

public class ListMetadataRecommendationsRequestValidator : AbstractValidator<ListMetadataRecommendationsRequest>
{
    public ListMetadataRecommendationsRequestValidator()
    {
        RuleFor(x => x.WebsiteId).NotEmpty();
        RuleFor(x => x.AuditId).NotEmpty();
    }
}

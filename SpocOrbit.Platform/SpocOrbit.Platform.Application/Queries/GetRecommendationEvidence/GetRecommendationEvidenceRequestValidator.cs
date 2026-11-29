using FluentValidation;

namespace SpocOrbit.Platform.Application.Queries.GetRecommendationEvidence;

public class GetRecommendationEvidenceRequestValidator : AbstractValidator<GetRecommendationEvidenceRequest>
{
    public GetRecommendationEvidenceRequestValidator()
    {
        RuleFor(x => x.WebsiteId).NotEmpty();
        RuleFor(x => x.Id).NotEmpty();
    }
}

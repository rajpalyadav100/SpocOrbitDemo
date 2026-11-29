using FluentValidation;

namespace SpocOrbit.Platform.Application.Queries.GetTechnicalTrends;

public class GetTechnicalTrendsRequestValidator : AbstractValidator<GetTechnicalTrendsRequest>
{
    public GetTechnicalTrendsRequestValidator()
    {
        RuleFor(x => x.WebsiteId).NotEmpty();
        RuleFor(x => x.Take).InclusiveBetween(1, 12);
    }
}

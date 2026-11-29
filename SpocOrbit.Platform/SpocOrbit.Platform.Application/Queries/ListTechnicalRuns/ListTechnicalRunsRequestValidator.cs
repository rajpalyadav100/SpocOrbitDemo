using FluentValidation;

namespace SpocOrbit.Platform.Application.Queries.ListTechnicalRuns;

public class ListTechnicalRunsRequestValidator : AbstractValidator<ListTechnicalRunsRequest>
{
    public ListTechnicalRunsRequestValidator()
    {
        RuleFor(x => x.WebsiteId).NotEmpty();
        RuleFor(x => x.Limit).InclusiveBetween(1, 50);
    }
}

using FluentValidation;

namespace SpocOrbit.Platform.Application.Queries.ListTechnicalRules;

public class ListTechnicalRulesRequestValidator : AbstractValidator<ListTechnicalRulesRequest>
{
    public ListTechnicalRulesRequestValidator()
    {
        RuleFor(x => x.WebsiteId).NotEmpty();
    }
}

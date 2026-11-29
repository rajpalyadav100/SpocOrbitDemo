using FluentValidation;

namespace SpocOrbit.Platform.Application.Queries.GetAiUsage;

public class GetAiUsageRequestValidator : AbstractValidator<GetAiUsageRequest>
{
    public GetAiUsageRequestValidator()
    {
        RuleFor(x => x.WebsiteId).NotEmpty();
    }
}

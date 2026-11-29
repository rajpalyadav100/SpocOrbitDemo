using FluentValidation;
using SpocOrbit.Platform.Application.Cms;

namespace SpocOrbit.Platform.Application.Queries.GetCmsChange;

public class GetCmsChangeRequestValidator : AbstractValidator<GetCmsChangeRequest>
{
    public GetCmsChangeRequestValidator()
    {
        RuleFor(x => x.WebsiteId).NotEmpty();
        RuleFor(x => x.ChangeId).NotEmpty();
    }
}

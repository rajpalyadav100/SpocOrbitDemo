using FluentValidation;
using SpocOrbit.Platform.Application.Cms;

namespace SpocOrbit.Platform.Application.Commands.RollbackCmsChange;

public class RollbackCmsChangeRequestValidator : AbstractValidator<RollbackCmsChangeRequest>
{
    public RollbackCmsChangeRequestValidator()
    {
        RuleFor(x => x.WebsiteId).NotEmpty();
        RuleFor(x => x.ChangeId).NotEmpty();
    }
}

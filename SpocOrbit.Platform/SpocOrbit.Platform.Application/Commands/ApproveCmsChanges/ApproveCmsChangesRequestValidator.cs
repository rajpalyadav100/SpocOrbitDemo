using FluentValidation;
using SpocOrbit.Platform.Application.Cms;

namespace SpocOrbit.Platform.Application.Commands.ApproveCmsChanges;

public class ApproveCmsChangesRequestValidator : AbstractValidator<ApproveCmsChangesRequest>
{
    public ApproveCmsChangesRequestValidator()
    {
        RuleFor(x => x.WebsiteId).NotEmpty();
        RuleFor(x => x.Items).NotEmpty();
        RuleForEach(x => x.Items).ChildRules(i => { i.RuleFor(y => y.ChangeId).NotEmpty(); i.RuleFor(y => y.PreviewVersion).NotEmpty().MaximumLength(64); });
    }
}

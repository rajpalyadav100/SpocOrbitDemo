using FluentValidation;
using SpocOrbit.Platform.Application.Cms;

namespace SpocOrbit.Platform.Application.Commands.ValidateCmsChanges;

public class ValidateCmsChangesRequestValidator : AbstractValidator<ValidateCmsChangesRequest>
{
    public ValidateCmsChangesRequestValidator()
    {
        RuleFor(x => x.WebsiteId).NotEmpty();
        RuleFor(x => x.ChangeIds).NotEmpty();
    }
}

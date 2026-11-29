using FluentValidation;

namespace SpocOrbit.Platform.Application.Commands.CreateCannibalizationFixTask;

public class CreateCannibalizationFixTaskRequestValidator : AbstractValidator<CreateCannibalizationFixTaskRequest>
{
    public CreateCannibalizationFixTaskRequestValidator()
    {
        RuleFor(x => x.WebsiteId).NotEmpty();
        RuleFor(x => x.CandidateId).NotEmpty();
        RuleFor(x => x.Note).MaximumLength(1000);
    }
}

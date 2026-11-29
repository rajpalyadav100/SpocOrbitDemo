using FluentValidation;

namespace SpocOrbit.Platform.Application.Commands.CreateOrganization;

public class CreateOrganizationRequestValidator : AbstractValidator<CreateOrganizationRequest>
{
    public CreateOrganizationRequestValidator()
    {
        RuleFor(x => x.Name)
            .NotEmpty().WithMessage("Organization name is required.")
            .MaximumLength(200).WithMessage("Organization name must be 200 characters or fewer.");
    }
}

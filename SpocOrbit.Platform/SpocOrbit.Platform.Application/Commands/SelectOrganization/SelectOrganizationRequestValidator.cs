using FluentValidation;

namespace SpocOrbit.Platform.Application.Commands.SelectOrganization;

public class SelectOrganizationRequestValidator : AbstractValidator<SelectOrganizationRequest>
{
    public SelectOrganizationRequestValidator()
    {
        RuleFor(x => x.OrganizationId).NotEmpty();
    }
}

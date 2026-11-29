using FluentValidation;

namespace SpocOrbit.Platform.Application.Commands.AddMember;

public class AddMemberRequestValidator : AbstractValidator<AddMemberRequest>
{
    public AddMemberRequestValidator()
    {
        RuleFor(x => x.OrganizationId).NotEmpty();
        RuleFor(x => x.Email)
            .NotEmpty().WithMessage("Member email is required.")
            .EmailAddress().WithMessage("Enter a valid email address.");
        RuleFor(x => x.Role).NotEmpty().WithMessage("Role is required.");
    }
}

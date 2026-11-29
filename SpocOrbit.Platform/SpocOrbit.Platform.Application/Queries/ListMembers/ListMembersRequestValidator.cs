using FluentValidation;

namespace SpocOrbit.Platform.Application.Queries.ListMembers;

public class ListMembersRequestValidator : AbstractValidator<ListMembersRequest>
{
    public ListMembersRequestValidator()
    {
        RuleFor(x => x.OrganizationId).NotEmpty();
    }
}

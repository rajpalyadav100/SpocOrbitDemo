using FluentValidation;
using SpocOrbit.Platform.Application.Cms;

namespace SpocOrbit.Platform.Application.Queries.GetCmsChangeStatus;

public class GetCmsChangeStatusRequestValidator : AbstractValidator<GetCmsChangeStatusRequest>
{
    public GetCmsChangeStatusRequestValidator()
    {
        RuleFor(x => x.WebsiteId).NotEmpty();
        RuleFor(x => x.ChangeId).NotEmpty();
    }
}

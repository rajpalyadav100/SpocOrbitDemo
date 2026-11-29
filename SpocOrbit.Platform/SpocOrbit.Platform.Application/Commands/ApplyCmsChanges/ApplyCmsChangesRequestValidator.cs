using FluentValidation;
using SpocOrbit.Platform.Application.Cms;

namespace SpocOrbit.Platform.Application.Commands.ApplyCmsChanges;

public class ApplyCmsChangesRequestValidator : AbstractValidator<ApplyCmsChangesRequest>
{
    public ApplyCmsChangesRequestValidator()
    {
        RuleFor(x => x.WebsiteId).NotEmpty();
        RuleFor(x => x.ApprovalId).NotEmpty();
        RuleFor(x => x.ChangeIds).NotEmpty();
        RuleFor(x => x.IdempotencyKey).MaximumLength(CmsRules.MaxIdempotencyKeyLength);
    }
}

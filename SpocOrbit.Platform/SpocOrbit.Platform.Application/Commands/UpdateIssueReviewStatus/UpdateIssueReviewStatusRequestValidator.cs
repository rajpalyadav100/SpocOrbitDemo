using FluentValidation;
using SpocOrbit.Platform.Application.Models.AuditHistory;

namespace SpocOrbit.Platform.Application.Commands.UpdateIssueReviewStatus;

public class UpdateIssueReviewStatusRequestValidator : AbstractValidator<UpdateIssueReviewStatusRequest>
{
    public UpdateIssueReviewStatusRequestValidator()
    {
        RuleFor(x => x.WebsiteId).NotEmpty();
        RuleFor(x => x.FindingId).NotEmpty();
        // GAP-18: the unified issue status set (the legacy None is accepted as Open).
        RuleFor(x => x.ReviewStatus).NotEmpty().Must(v => IssueStatuses.Normalize(v) is not null).WithMessage(IssueStatuses.SettableMessage);
    }
}

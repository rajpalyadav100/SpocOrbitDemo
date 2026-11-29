using FluentValidation;
using SpocOrbit.Platform.Application.Models.LinksImages;

namespace SpocOrbit.Platform.Application.Commands.UpdateLinksImagesIssueStatus;

public class UpdateLinksImagesIssueStatusRequestValidator : AbstractValidator<UpdateLinksImagesIssueStatusRequest>
{
    public UpdateLinksImagesIssueStatusRequestValidator()
    {
        RuleFor(x => x.WebsiteId).NotEmpty();
        RuleFor(x => x.AuditId).NotEmpty();
        RuleFor(x => x.IssueId).NotEmpty();
        // GAP-18: the unified issue status set plus the GAP-10 per-audit IgnoredThisRun overlay; Resolved still only follows a passed verification.
        RuleFor(x => x.Status).NotEmpty().Must(v => LinksImagesIssueStatuses.Settable.Contains(v, StringComparer.OrdinalIgnoreCase))
            .WithMessage("Status must be Open, InReview, Accepted, Ignored, Fixed or IgnoredThisRun.");
    }
}

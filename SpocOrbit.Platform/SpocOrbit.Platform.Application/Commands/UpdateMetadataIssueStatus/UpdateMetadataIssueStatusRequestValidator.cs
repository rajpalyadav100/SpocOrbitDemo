using FluentValidation;
using SpocOrbit.Platform.Application.Models.AuditHistory;

namespace SpocOrbit.Platform.Application.Commands.UpdateMetadataIssueStatus;

/// <summary>GAP-24: the unified issue status set plus the GAP-10 per-audit IgnoredThisRun overlay; Resolved still only follows a passed verification.</summary>
public class UpdateMetadataIssueStatusRequestValidator : AbstractValidator<UpdateMetadataIssueStatusRequest>
{
    public UpdateMetadataIssueStatusRequestValidator()
    {
        RuleFor(x => x.WebsiteId).NotEmpty();
        RuleFor(x => x.AuditId).NotEmpty();
        RuleFor(x => x.IssueId).NotEmpty();
        RuleFor(x => x.Status).NotEmpty().Must(v => IssueStatuses.SettableWithRunOverlay.Contains(v, StringComparer.OrdinalIgnoreCase))
            .WithMessage(IssueStatuses.SettableWithRunOverlayMessage);
    }
}

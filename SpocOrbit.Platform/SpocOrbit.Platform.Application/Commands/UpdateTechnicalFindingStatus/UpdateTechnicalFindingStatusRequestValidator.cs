using FluentValidation;
using SpocOrbit.Platform.Application.Models.AuditHistory;

namespace SpocOrbit.Platform.Application.Commands.UpdateTechnicalFindingStatus;

/// <summary>GAP-24: the unified issue status set plus the GAP-10 per-audit IgnoredThisRun overlay; Resolved still only follows a passed verification.</summary>
public class UpdateTechnicalFindingStatusRequestValidator : AbstractValidator<UpdateTechnicalFindingStatusRequest>
{
    public UpdateTechnicalFindingStatusRequestValidator()
    {
        RuleFor(x => x.WebsiteId).NotEmpty();
        RuleFor(x => x.CrawlJobId).NotEmpty();
        RuleFor(x => x.FindingId).NotEmpty();
        RuleFor(x => x.Status).NotEmpty().Must(v => IssueStatuses.SettableWithRunOverlay.Contains(v, StringComparer.OrdinalIgnoreCase))
            .WithMessage(IssueStatuses.SettableWithRunOverlayMessage);
    }
}

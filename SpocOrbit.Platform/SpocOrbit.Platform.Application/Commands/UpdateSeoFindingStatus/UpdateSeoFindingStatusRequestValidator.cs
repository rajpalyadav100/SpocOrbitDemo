using FluentValidation;
using SpocOrbit.Platform.Application.Models.AuditHistory;

namespace SpocOrbit.Platform.Application.Commands.UpdateSeoFindingStatus;

/// <summary>GAP-18: the SEO finding status is one of the unified issue statuses. Resolved passes validation on purpose so the handler can record the
/// attempt and answer 409 (BE-FIX-002: Resolved only follows a passed verification).</summary>
public class UpdateSeoFindingStatusRequestValidator : AbstractValidator<UpdateSeoFindingStatusRequest>
{
    public UpdateSeoFindingStatusRequestValidator()
    {
        RuleFor(x => x.WebsiteId).NotEmpty();
        RuleFor(x => x.FindingId).NotEmpty();
        RuleFor(x => x.Status).NotEmpty()
            .Must(v => IssueStatuses.Normalize(v) is not null || string.Equals(v, IssueStatuses.Resolved, StringComparison.OrdinalIgnoreCase))
            .WithMessage(IssueStatuses.SettableMessage);
    }
}

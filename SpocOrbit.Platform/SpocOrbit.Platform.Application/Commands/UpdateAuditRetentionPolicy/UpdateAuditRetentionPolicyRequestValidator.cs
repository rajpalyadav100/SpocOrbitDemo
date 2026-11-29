using FluentValidation;
using SpocOrbit.Platform.Application.Models.AuditRetention;

namespace SpocOrbit.Platform.Application.Commands.UpdateAuditRetentionPolicy;

/// <summary>Shape checks only; the minimums and the plan limit are enforced by the service (422 with field errors).</summary>
public class UpdateAuditRetentionPolicyRequestValidator : AbstractValidator<UpdateAuditRetentionPolicyRequest>
{
    public UpdateAuditRetentionPolicyRequestValidator()
    {
        RuleFor(x => x.WebsiteId).NotEqual(Guid.Empty).When(x => x.WebsiteId.HasValue);
        RuleFor(x => x.SnapshotRetentionDays).InclusiveBetween(1, AuditRetentionRules.AbsoluteMaxDays);
        RuleFor(x => x.PageDataRetentionDays).InclusiveBetween(1, AuditRetentionRules.AbsoluteMaxDays);
        RuleFor(x => x.ComparisonRetentionDays).InclusiveBetween(1, AuditRetentionRules.AbsoluteMaxDays);
    }
}

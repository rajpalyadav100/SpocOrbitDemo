using FluentValidation;
using SpocOrbit.Platform.Application.AuditHistory;
using SpocOrbit.Platform.Application.Models.AuditHistory;

namespace SpocOrbit.Platform.Application.Queries.ListAuditSnapshotIssues;

public class ListAuditSnapshotIssuesRequestValidator : AbstractValidator<ListAuditSnapshotIssuesRequest>
{
    public ListAuditSnapshotIssuesRequestValidator()
    {
        RuleFor(x => x.WebsiteId).NotEmpty();
        RuleFor(x => x.SnapshotId).NotEmpty();
        RuleFor(x => x.Page).GreaterThanOrEqualTo(1);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 100);
        RuleFor(x => x.Search).MaximumLength(AuditHistoryValidation.MaxSearchLength);
        RuleFor(x => x.Category).MaximumLength(100);
        RuleFor(x => x.Severity).Must(v => AuditHistoryValidation.IsAllOrOneOf(v, AuditHistoryRules.Severities));
    }
}

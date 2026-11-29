using FluentValidation;
using SpocOrbit.Platform.Application.AuditHistory;

namespace SpocOrbit.Platform.Application.Queries.ListAuditNotificationHistory;

public class ListAuditNotificationHistoryRequestValidator : AbstractValidator<ListAuditNotificationHistoryRequest>
{
    public ListAuditNotificationHistoryRequestValidator()
    {
        RuleFor(x => x.Page).GreaterThanOrEqualTo(1);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 100);
        RuleFor(x => x.Status).Must(v => AuditHistoryValidation.IsAllOrOneOf(v, new[] { "Pending", "Sent", "Failed" }));
    }
}

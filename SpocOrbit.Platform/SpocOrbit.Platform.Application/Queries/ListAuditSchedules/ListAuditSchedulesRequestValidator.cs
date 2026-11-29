using FluentValidation;
using SpocOrbit.Platform.Application.AuditHistory;
using SpocOrbit.Platform.Application.Models.AuditSchedule;

namespace SpocOrbit.Platform.Application.Queries.ListAuditSchedules;

public class ListAuditSchedulesRequestValidator : AbstractValidator<ListAuditSchedulesRequest>
{
    public ListAuditSchedulesRequestValidator()
    {
        RuleFor(x => x.Page).GreaterThanOrEqualTo(1);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 100);
        RuleFor(x => x.Status).Must(v => AuditHistoryValidation.IsAllOrOneOf(v,
            new[] { AuditScheduleRules.Active, AuditScheduleRules.Disabled, AuditScheduleRules.Archived }));
    }
}

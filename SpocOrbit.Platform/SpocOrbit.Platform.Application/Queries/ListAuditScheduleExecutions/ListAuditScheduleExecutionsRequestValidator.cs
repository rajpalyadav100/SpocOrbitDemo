using FluentValidation;

namespace SpocOrbit.Platform.Application.Queries.ListAuditScheduleExecutions;

public class ListAuditScheduleExecutionsRequestValidator : AbstractValidator<ListAuditScheduleExecutionsRequest>
{
    public ListAuditScheduleExecutionsRequestValidator()
    {
        RuleFor(x => x.WebsiteId).NotEmpty();
        RuleFor(x => x.ScheduleId).NotEmpty();
        RuleFor(x => x.Page).GreaterThanOrEqualTo(1);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 100);
    }
}

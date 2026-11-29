using FluentValidation;

namespace SpocOrbit.Platform.Application.Queries.GetAuditSchedule;

public class GetAuditScheduleRequestValidator : AbstractValidator<GetAuditScheduleRequest>
{
    public GetAuditScheduleRequestValidator()
    {
        RuleFor(x => x.WebsiteId).NotEmpty();
        RuleFor(x => x.ScheduleId).NotEmpty();
    }
}

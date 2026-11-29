using FluentValidation;

namespace SpocOrbit.Platform.Application.Commands.ArchiveAuditSchedule;

public class ArchiveAuditScheduleRequestValidator : AbstractValidator<ArchiveAuditScheduleRequest>
{
    public ArchiveAuditScheduleRequestValidator()
    {
        RuleFor(x => x.WebsiteId).NotEmpty();
        RuleFor(x => x.ScheduleId).NotEmpty();
    }
}

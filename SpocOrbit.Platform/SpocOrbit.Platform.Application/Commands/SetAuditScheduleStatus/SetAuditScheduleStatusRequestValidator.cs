using FluentValidation;
using SpocOrbit.Platform.Application.Models.AuditSchedule;

namespace SpocOrbit.Platform.Application.Commands.SetAuditScheduleStatus;

public class SetAuditScheduleStatusRequestValidator : AbstractValidator<SetAuditScheduleStatusRequest>
{
    public SetAuditScheduleStatusRequestValidator()
    {
        RuleFor(x => x.WebsiteId).NotEmpty();
        RuleFor(x => x.ScheduleId).NotEmpty();
        RuleFor(x => x.Status).NotEmpty()
            .Must(v => AuditScheduleRules.SettableStatuses.Contains(v, StringComparer.OrdinalIgnoreCase))
            .WithMessage("Status must be Active or Disabled.");
    }
}

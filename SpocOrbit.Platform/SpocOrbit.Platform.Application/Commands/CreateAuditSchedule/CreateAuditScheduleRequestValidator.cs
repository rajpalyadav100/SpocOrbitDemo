using FluentValidation;
using SpocOrbit.Platform.Application.Models.AuditSchedule;
using SpocOrbit.Platform.Application.Scheduling;

namespace SpocOrbit.Platform.Application.Commands.CreateAuditSchedule;

/// <summary>Shape checks only; timezone, time format, scope URLs and plan rules are enforced by the service (422 with field errors).</summary>
public class CreateAuditScheduleRequestValidator : AbstractValidator<CreateAuditScheduleRequest>
{
    public CreateAuditScheduleRequestValidator()
    {
        RuleFor(x => x.WebsiteId).NotEmpty();
        RuleFor(x => x.Frequency).NotEmpty();
        RuleFor(x => x.Name).MaximumLength(AuditScheduleRules.MaxNameLength);
        RuleFor(x => x.Timezone).MaximumLength(100);
        RuleFor(x => x.TimeOfDay).NotEmpty().MaximumLength(5);
        RuleFor(x => x.DayOfWeek).InclusiveBetween(0, 6).When(x => x.DayOfWeek.HasValue);
        // GAP-30
        RuleFor(x => x.DayOfMonth).InclusiveBetween(1, ScheduleCalculator.MaxDayOfMonth).When(x => x.DayOfMonth.HasValue);
        RuleFor(x => x.SelectedPages).Must(p => p is null || p.Count <= AuditScheduleRules.MaxSelectedPages)
            .WithMessage($"Choose at most {AuditScheduleRules.MaxSelectedPages} pages.");
        RuleForEach(x => x.SelectedPages).MaximumLength(2048);
    }
}

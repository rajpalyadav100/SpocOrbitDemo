using FluentValidation;
using SpocOrbit.Platform.Application.Scheduling;

namespace SpocOrbit.Platform.Application.Commands.SaveOnPageSettings;

/// <summary>
/// DG-ON-017: shape checks only. Module codes, timezone, plan limits, URL scope and server maximums are enforced by the service
/// (422 with field keys such as <c>scope.maxPages</c>; 402 for plan-gated choices).
/// </summary>
public class SaveOnPageSettingsRequestValidator : AbstractValidator<SaveOnPageSettingsRequest>
{
    public SaveOnPageSettingsRequestValidator()
    {
        RuleFor(x => x.WebsiteId).NotEmpty();

        RuleFor(x => x.Modules!).Must(l => l.Count <= 20).When(x => x.Modules is not null)
            .WithMessage("At most 20 modules can be listed.");
        RuleForEach(x => x.Modules!).NotEmpty().MaximumLength(50).When(x => x.Modules is not null);

        When(x => x.Schedule is not null, () =>
        {
            RuleFor(x => x.Schedule!.Frequency).NotEmpty().MaximumLength(20);
            RuleFor(x => x.Schedule!.TimeOfDay).NotEmpty().Matches(@"^\d{2}:\d{2}$").WithMessage("Time must be HH:mm.");
            RuleFor(x => x.Schedule!.DayOfWeek).InclusiveBetween(0, 6).When(x => x.Schedule!.DayOfWeek is not null);
            // GAP-30
            RuleFor(x => x.Schedule!.DayOfMonth).InclusiveBetween(1, ScheduleCalculator.MaxDayOfMonth).When(x => x.Schedule!.DayOfMonth is not null);
            RuleFor(x => x.Schedule!.Timezone).MaximumLength(100);
        });

        When(x => x.Scope is not null, () =>
        {
            RuleFor(x => x.Scope!.SourceMode).MaximumLength(20);
            RuleFor(x => x.Scope!.SitemapUrl).MaximumLength(2048);
            RuleFor(x => x.Scope!.MaxPages).GreaterThan(0).When(x => x.Scope!.MaxPages is not null);
            RuleFor(x => x.Scope!.MaxDepth).GreaterThanOrEqualTo(0).When(x => x.Scope!.MaxDepth is not null);
        });

        RuleFor(x => x.Execution!.MaxRetries).GreaterThanOrEqualTo(0)
            .When(x => x.Execution is not null && x.Execution.MaxRetries is not null);
    }
}

using FluentValidation;
using SpocOrbit.Platform.Application.Configuration;
using SpocOrbit.Platform.Application.Ports.In;

namespace SpocOrbit.Platform.Application.Dashboard;

/// <summary>BE-DASH-001: filters shared by every dashboard request. There is deliberately no organization id: the tenant comes only
/// from the token. <c>WebsiteId</c> narrows to one website (404 when it is not the caller's).</summary>
public abstract class DashboardFilterRequest
{
    public Guid? WebsiteId { get; set; }
    public DateOnly? From { get; set; }
    public DateOnly? To { get; set; }
    public string? TimeZone { get; set; }

    public DashboardQuery ToQuery() => new(WebsiteId, From, To, TimeZone);
}

/// <summary>BE-DASH-001: validation shared by every dashboard request.</summary>
public static class DashboardFilterRules
{
    public static void Apply<T>(AbstractValidator<T> validator) where T : DashboardFilterRequest
    {
        validator.RuleFor(x => x.WebsiteId).NotEqual(Guid.Empty).When(x => x.WebsiteId.HasValue);
        validator.RuleFor(x => x.TimeZone).Must(z => DashboardPeriod.ResolveZone(z) is not null)
            .WithMessage("Unknown timezone.");
        validator.RuleFor(x => x).Must(x => !x.From.HasValue || !x.To.HasValue || x.From <= x.To)
            .WithMessage("'from' must not be after 'to'.");
        validator.RuleFor(x => x).Must(x => !x.From.HasValue || !x.To.HasValue
                || x.To.Value.DayNumber - x.From.Value.DayNumber + 1 <= DashboardLimits.MaxRangeDays)
            .WithMessage($"The range must be at most {DashboardLimits.MaxRangeDays} days.");
    }
}

using SpocOrbit.Platform.Application.Scheduling;

namespace SpocOrbit.Platform.Application.Dashboard;

/// <summary>BE-DASH-001: the dashboard's documented date handling. The week is ISO (Monday 00:00 local to the next Monday 00:00 local)
/// in the requested IANA/Windows timezone (UTC when none is given). A period is a set of local calendar days, inclusive; its UTC
/// instants are [StartUtc, EndUtcExclusive). Pure, so it is unit tested without a database.</summary>
public sealed record DashboardPeriod(DateOnly From, DateOnly To, DateTimeOffset StartUtc, DateTimeOffset EndUtcExclusive, TimeZoneInfo Zone)
{
    public string ZoneId => Zone.Id;

    /// <summary>Resolves the timezone (empty = UTC). Returns null for an unknown id.</summary>
    public static TimeZoneInfo? ResolveZone(string? id) =>
        string.IsNullOrWhiteSpace(id) ? TimeZoneInfo.Utc
        : ScheduleCalculator.TryResolveTimeZone(id, out var zone) ? zone : null;

    /// <summary>Builds the period; defaults to the last <paramref name="defaultDays"/> local days ending today.</summary>
    public static DashboardPeriod Create(DateOnly? from, DateOnly? to, TimeZoneInfo zone, DateTimeOffset nowUtc, int defaultDays)
    {
        var today = LocalDate(nowUtc, zone);
        var end = to ?? today;
        var start = from ?? end.AddDays(-(Math.Max(1, defaultDays) - 1));
        return new DashboardPeriod(start, end, StartOfDay(start, zone), StartOfDay(end.AddDays(1), zone), zone);
    }

    /// <summary>The ISO week containing <paramref name="nowUtc"/> in <paramref name="zone"/>.</summary>
    public static (DateTimeOffset Start, DateTimeOffset EndExclusive) WeekBounds(DateTimeOffset nowUtc, TimeZoneInfo zone)
    {
        var today = LocalDate(nowUtc, zone);
        var monday = today.AddDays(-(((int)today.DayOfWeek + 6) % 7));
        return (StartOfDay(monday, zone), StartOfDay(monday.AddDays(7), zone));
    }

    /// <summary>The local calendar day an instant falls on.</summary>
    public static DateOnly LocalDate(DateTimeOffset instant, TimeZoneInfo zone) =>
        DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(instant, zone).DateTime);

    private static DateTimeOffset StartOfDay(DateOnly date, TimeZoneInfo zone)
    {
        var wall = DateTime.SpecifyKind(date.ToDateTime(TimeOnly.MinValue), DateTimeKind.Unspecified);
        if (zone.IsInvalidTime(wall))
        {
            wall = wall.AddHours(1); // midnight skipped by a DST jump: the day starts at the first valid instant
        }

        return new DateTimeOffset(TimeZoneInfo.ConvertTimeToUtc(wall, zone), TimeSpan.Zero);
    }
}

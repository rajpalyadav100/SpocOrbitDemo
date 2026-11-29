using System.Globalization;
using SpocOrbit.Platform.Domain.Enum;

namespace SpocOrbit.Platform.Application.Scheduling;

/// <summary>
/// DG-ON-013 F2: pure, timezone-aware next-run calculation for recurring audits (Daily / Weekly; GAP-30 adds Monthly on a day of month 1-28).
/// Missed-run policy: a due schedule runs once and then jumps to the next FUTURE slot, never one catch-up run per missed period.
/// </summary>
public static class ScheduleCalculator
{
    public static bool TryResolveTimeZone(string? id, out TimeZoneInfo zone)
    {
        zone = TimeZoneInfo.Utc;
        if (string.IsNullOrWhiteSpace(id))
        {
            return false;
        }
        try
        {
            zone = TimeZoneInfo.FindSystemTimeZoneById(id.Trim());
            return true;
        }
        catch (Exception ex) when (ex is TimeZoneNotFoundException or InvalidTimeZoneException)
        {
            return false;
        }
    }

    /// <summary>Parses "HH:mm" (24-hour).</summary>
    public static bool TryParseTimeOfDay(string? text, out TimeSpan time) =>
        TimeSpan.TryParseExact(text?.Trim(), @"hh\:mm", CultureInfo.InvariantCulture, out time)
        && time >= TimeSpan.Zero && time < TimeSpan.FromDays(1);

    /// <summary>GAP-30: Monthly schedules run on a day of month from 1 to 28, so every month has the day.</summary>
    public const int MaxDayOfMonth = 28;

    /// <param name="after">The instant the next run must be strictly after (normally "now").</param>
    /// <param name="legacyAnchor">Rows created before time-of-day existed keep their old cadence: anchor + k * interval.</param>
    /// <param name="dayOfMonth">GAP-30: day of month (1-28) for Monthly; defaults to today's local day (capped at 28) when missing.</param>
    /// <returns>The next run in UTC, or null for Manual or an unresolvable timezone.</returns>
    public static DateTimeOffset? NextRun(CrawlFrequency frequency, string? timezoneId, int? dayOfWeek, TimeSpan? timeOfDay,
        DateTimeOffset after, DateTimeOffset? legacyAnchor = null, int? dayOfMonth = null)
    {
        if (frequency == CrawlFrequency.Manual)
        {
            return null;
        }

        if (timeOfDay is null)
        {
            var anchor = legacyAnchor ?? after;
            if (anchor > after)
            {
                return anchor;
            }
            if (frequency == CrawlFrequency.Monthly)
            {
                // GAP-30: calendar months, not a fixed interval (months differ in length).
                var months = (after.Year - anchor.Year) * 12 + after.Month - anchor.Month;
                var next = anchor.AddMonths(Math.Max(0, months));
                return next > after ? next : anchor.AddMonths(Math.Max(0, months) + 1);
            }
            var interval = frequency == CrawlFrequency.Weekly ? TimeSpan.FromDays(7) : TimeSpan.FromDays(1);
            var periods = (long)Math.Floor((after - anchor) / interval) + 1;
            return anchor + TimeSpan.FromTicks(interval.Ticks * periods);
        }

        if (!TryResolveTimeZone(timezoneId, out var zone))
        {
            return null;
        }

        var local = TimeZoneInfo.ConvertTime(after, zone);

        if (frequency == CrawlFrequency.Monthly)
        {
            // GAP-30: this month's slot if it is still ahead, otherwise next month's.
            var day = Math.Clamp(dayOfMonth ?? local.Day, 1, MaxDayOfMonth);
            var firstOfMonth = new DateTime(local.Year, local.Month, 1);
            for (var offsetMonths = 0; offsetMonths <= 1; offsetMonths++)
            {
                var candidate = AtLocal(firstOfMonth.AddMonths(offsetMonths).AddDays(day - 1), timeOfDay.Value, zone);
                if (candidate > after)
                {
                    return candidate;
                }
            }
            return null;
        }

        for (var offsetDays = 0; offsetDays <= 8; offsetDays++)
        {
            var date = local.Date.AddDays(offsetDays);
            if (frequency == CrawlFrequency.Weekly && (int)date.DayOfWeek != (dayOfWeek ?? (int)local.DayOfWeek))
            {
                continue;
            }

            var candidate = AtLocal(date, timeOfDay.Value, zone);
            if (candidate > after)
            {
                return candidate;
            }
        }
        return null;
    }

    /// <summary>The wall-clock <paramref name="time"/> on <paramref name="date"/> in <paramref name="zone"/>, as an absolute instant.</summary>
    private static DateTimeOffset AtLocal(DateTime date, TimeSpan time, TimeZoneInfo zone)
    {
        var wall = DateTime.SpecifyKind(date.Date + time, DateTimeKind.Unspecified);
        if (zone.IsInvalidTime(wall))
        {
            wall = wall.AddHours(1); // spring-forward gap: run at the first valid wall-clock time
        }
        return new DateTimeOffset(wall, zone.GetUtcOffset(wall)); // ambiguous (fall-back) times resolve to the standard offset
    }
}

using FluentAssertions;
using SpocOrbit.Platform.Application.Dashboard;
using Xunit;

namespace SpocOrbit.Platform.Tests.Application;

/// <summary>BE-DASH-001: the documented week boundary (ISO Monday start in the requested timezone) and period instants.</summary>
public sealed class DashboardPeriodTests
{
    [Fact]
    public void WeekBounds_UtcMidweek_IsMondayToNextMonday()
    {
        var now = new DateTimeOffset(2026, 11, 18, 12, 0, 0, TimeSpan.Zero); // Wednesday

        var (start, end) = DashboardPeriod.WeekBounds(now, TimeZoneInfo.Utc);

        start.Should().Be(new DateTimeOffset(2026, 11, 16, 0, 0, 0, TimeSpan.Zero));
        end.Should().Be(new DateTimeOffset(2026, 11, 23, 0, 0, 0, TimeSpan.Zero));
    }

    [Fact]
    public void WeekBounds_SundayNightUtc_IsAlreadyMondayInZoneAhead()
    {
        var now = new DateTimeOffset(2026, 11, 22, 20, 0, 0, TimeSpan.Zero); // Sunday UTC = Monday 01:30 in Kolkata
        var kolkata = DashboardPeriod.ResolveZone("Asia/Kolkata")!;

        var (utcStart, _) = DashboardPeriod.WeekBounds(now, TimeZoneInfo.Utc);
        var (start, end) = DashboardPeriod.WeekBounds(now, kolkata);

        utcStart.Should().Be(new DateTimeOffset(2026, 11, 16, 0, 0, 0, TimeSpan.Zero));
        start.Should().Be(new DateTimeOffset(2026, 11, 22, 18, 30, 0, TimeSpan.Zero)); // Monday 00:00 IST
        end.Should().Be(new DateTimeOffset(2026, 11, 29, 18, 30, 0, TimeSpan.Zero));
    }

    [Fact]
    public void Create_WithoutDates_CoversTheTrailingDaysEndingToday()
    {
        var now = new DateTimeOffset(2026, 11, 18, 12, 0, 0, TimeSpan.Zero);

        var period = DashboardPeriod.Create(null, null, TimeZoneInfo.Utc, now, 30);

        period.To.Should().Be(new DateOnly(2026, 11, 18));
        period.From.Should().Be(new DateOnly(2026, 10, 20));
        period.EndUtcExclusive.Should().Be(new DateTimeOffset(2026, 11, 19, 0, 0, 0, TimeSpan.Zero));
    }

    [Fact]
    public void ResolveZone_UnknownId_IsNull()
    {
        DashboardPeriod.ResolveZone("Not/AZone").Should().BeNull();
        DashboardPeriod.ResolveZone(null).Should().Be(TimeZoneInfo.Utc);
    }
}

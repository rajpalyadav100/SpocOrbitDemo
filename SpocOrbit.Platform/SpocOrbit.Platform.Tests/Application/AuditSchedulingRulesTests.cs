using FluentAssertions;
using SpocOrbit.Platform.Application.Models.AuditNotifications;
using SpocOrbit.Platform.Application.Models.AuditRetention;
using SpocOrbit.Platform.Application.Scheduling;
using SpocOrbit.Platform.Application.Services;
using SpocOrbit.Platform.Domain.Enum;
using Xunit;

namespace SpocOrbit.Platform.Tests.Application;

/// <summary>DG-ON-013 F2: next-run calculation, retention validation and notification recipient/preference rules (pure logic).</summary>
public sealed class AuditSchedulingRulesTests
{
    private static readonly DateTimeOffset After = new(2026, 8, 22, 12, 0, 0, TimeSpan.Zero); // a Saturday

    [Fact]
    public void NextRun_DailyUtc_IsTheNextTimeOfDay()
    {
        var next = ScheduleCalculator.NextRun(CrawlFrequency.Daily, "UTC", null, TimeSpan.FromHours(9), After);

        next.Should().Be(new DateTimeOffset(2026, 8, 23, 9, 0, 0, TimeSpan.Zero));
    }

    [Fact]
    public void NextRun_DailyInAnotherTimezone_IsConvertedToUtc()
    {
        var next = ScheduleCalculator.NextRun(CrawlFrequency.Daily, "Asia/Kolkata", null, TimeSpan.FromHours(9), After);

        next.Should().Be(new DateTimeOffset(2026, 8, 23, 3, 30, 0, TimeSpan.Zero)); // 09:00 IST
    }

    [Fact]
    public void NextRun_Weekly_UsesTheConfiguredDay()
    {
        var next = ScheduleCalculator.NextRun(CrawlFrequency.Weekly, "UTC", (int)DayOfWeek.Monday, TimeSpan.FromHours(9), After);

        next.Should().Be(new DateTimeOffset(2026, 8, 24, 9, 0, 0, TimeSpan.Zero));
    }

    [Theory] // GAP-30: the chosen day this month when still ahead, otherwise next month; a run on the slot moves it one month on.
    [InlineData(25, "2026-08-22T12:00:00Z", "2026-08-25T09:00:00Z")]
    [InlineData(15, "2026-08-22T12:00:00Z", "2026-09-15T09:00:00Z")]
    [InlineData(15, "2026-09-15T09:00:00Z", "2026-10-15T09:00:00Z")]
    public void NextRun_Monthly_UsesTheConfiguredDayAndAdvancesOneMonth(int dayOfMonth, string after, string expected)
    {
        var next = ScheduleCalculator.NextRun(CrawlFrequency.Monthly, "UTC", null, TimeSpan.FromHours(9), DateTimeOffset.Parse(after),
            dayOfMonth: dayOfMonth);

        next.Should().Be(DateTimeOffset.Parse(expected));
    }

    [Fact]
    public void NextRun_MissedPeriods_JumpToTheNextFutureSlotOnce()
    {
        var overdue = After.AddDays(-10);

        var next = ScheduleCalculator.NextRun(CrawlFrequency.Daily, "UTC", null, null, After, overdue);

        next.Should().BeAfter(After).And.BeOnOrBefore(After.AddDays(1));
    }

    [Fact]
    public void NextRun_ManualOrUnknownTimezone_HasNoNextRun()
    {
        ScheduleCalculator.NextRun(CrawlFrequency.Manual, "UTC", null, TimeSpan.FromHours(9), After).Should().BeNull();
        ScheduleCalculator.NextRun(CrawlFrequency.Daily, "Not/AZone", null, TimeSpan.FromHours(9), After).Should().BeNull();
    }

    [Theory]
    [InlineData("09:30", true)]
    [InlineData("24:00", false)]
    [InlineData("9am", false)]
    public void TryParseTimeOfDay_AcceptsOnlyHHmm(string text, bool valid) =>
        ScheduleCalculator.TryParseTimeOfDay(text, out _).Should().Be(valid);

    [Fact]
    public void RetentionValidate_WithinPlanLimit_IsValid() =>
        AuditRetentionRules.Validate(new RetentionPolicyValues(365, 30, 180, true), planMaxDays: 365).Should().BeEmpty();

    [Fact]
    public void RetentionValidate_AbovePlanLimitOrBelowMinimum_IsRejectedPerField()
    {
        var errors = AuditRetentionRules.Validate(new RetentionPolicyValues(400, 3, 180, true), planMaxDays: 365);

        errors.Keys.Should().BeEquivalentTo("snapshotRetentionDays", "pageDataRetentionDays");
    }

    [Fact]
    public void RetentionValidate_PageDataLongerThanSnapshots_IsRejected() =>
        AuditRetentionRules.Validate(new RetentionPolicyValues(60, 90, 60, false), planMaxDays: 365)
            .Should().ContainKey("pageDataRetentionDays");

    [Fact]
    public void Notifications_FailureAndScheduledNoticesGoOnlyToAdministrators()
    {
        AuditNotificationService.IsAuthorizedRecipient(ReportDeliveryType.AuditFailed, (int)OrganizationRole.Member).Should().BeFalse();
        AuditNotificationService.IsAuthorizedRecipient(ReportDeliveryType.AuditFailed, (int)OrganizationRole.Admin).Should().BeTrue();
        AuditNotificationService.IsAuthorizedRecipient(ReportDeliveryType.AuditCompleted, (int)OrganizationRole.Member).Should().BeTrue();
    }

    [Fact]
    public void Notifications_FollowTheMembersOwnPreference()
    {
        var pref = new AuditNotificationPreferenceRow { RegressedIssues = false };

        AuditNotificationService.Wants(ReportDeliveryType.RegressedIssues, pref).Should().BeFalse();
        AuditNotificationService.Wants(ReportDeliveryType.NewIssues, pref).Should().BeTrue();
        AuditNotificationService.Wants(ReportDeliveryType.ScheduledRun, pref).Should().BeFalse("scheduled-run notices are opt-in");
    }

    // DG-ON-017: the plan-limit notice follows its own preference (on by default).
    [Fact]
    public void Wants_CrawlLimitReached_FollowsPreference()
    {
        AuditNotificationService.Wants(ReportDeliveryType.CrawlLimitReached, new AuditNotificationPreferenceRow()).Should().BeTrue();
        AuditNotificationService.Wants(ReportDeliveryType.CrawlLimitReached, new AuditNotificationPreferenceRow { CrawlLimitReached = false })
            .Should().BeFalse();
    }
}

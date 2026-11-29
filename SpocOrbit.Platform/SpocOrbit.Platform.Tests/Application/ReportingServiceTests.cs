using SpocOrbit.Platform.Application.Models.Monitoring;
using SpocOrbit.Platform.Application.Models.Notifications;
using SpocOrbit.Platform.Application.Models.Organizations;
using SpocOrbit.Platform.Application.Models.Websites;
using SpocOrbit.Platform.Application.Ports.Out;
using SpocOrbit.Platform.Application.Services;
using SpocOrbit.Platform.Domain.Entities.Identity;
using SpocOrbit.Platform.Domain.Entities.Websites;
using SpocOrbit.Platform.Domain.Enum;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace SpocOrbit.Platform.Tests.Application;

public class ReportingServiceTests
{
    private static readonly Guid OrgId = Guid.NewGuid();
    private static readonly Guid WebsiteId = Guid.NewGuid();
    private static readonly Guid UserId = Guid.NewGuid();

    private static ReportingService BuildService(FakeComparisons comparisons, FakeReporting reporting,
        FakePreferences? preferences = null, FakeEmail? email = null, SpocOrbit.Platform.Application.Configuration.ReportingOptions? options = null,
        bool emailIncluded = true) =>
        new(comparisons, reporting, preferences ?? new FakePreferences(), new FakeOrganizations(),
            new FakeWebsites(), email ?? new FakeEmail(true), options ?? new SpocOrbit.Platform.Application.Configuration.ReportingOptions(),
            NullLogger<ReportingService>.Instance, new SpocOrbit.Platform.Tests.TestSupport.FakeEntitlements(emailIncluded));

    private static ComparisonSummaryRow MakeComparison(bool isBaseline = false, int newCount = 0, int resolvedCount = 0,
        int regressedCount = 0, int unchangedCount = 0, int baselineCount = 0) => new()
    {
        Id = Guid.NewGuid(), CrawlJobId = Guid.NewGuid(), IsBaseline = isBaseline, NewCount = newCount,
        ResolvedCount = resolvedCount, RegressedCount = regressedCount, UnchangedCount = unchangedCount,
        BaselineCount = baselineCount, CreatedAt = DateTimeOffset.UtcNow
    };

    // ---- Report generation ----

    [Fact]
    public async Task ProcessComparisonAsync_NoPreviousReport_GeneratesOne()
    {
        var comparisons = new FakeComparisons { Latest = MakeComparison(newCount: 3, resolvedCount: 1, unchangedCount: 10) };
        var reporting = new FakeReporting();
        var svc = BuildService(comparisons, reporting);

        await svc.ProcessComparisonAsync(OrgId, WebsiteId);

        reporting.SavedReports.Should().ContainSingle();
        reporting.SavedReports[0].NewCount.Should().Be(3);
        reporting.SavedReports[0].ResolvedCount.Should().Be(1);
    }

    [Fact]
    public async Task ProcessComparisonAsync_LastReportRecent_DoesNotRegenerate()
    {
        var comparisons = new FakeComparisons { Latest = MakeComparison(newCount: 5) };
        var reporting = new FakeReporting
        {
            LastReport = new WeeklyReportRow { Id = Guid.NewGuid(), GeneratedAt = DateTimeOffset.UtcNow.AddDays(-1) }
        };
        var svc = BuildService(comparisons, reporting);

        await svc.ProcessComparisonAsync(OrgId, WebsiteId);

        reporting.SavedReports.Should().BeEmpty();
    }

    [Fact]
    public async Task ProcessComparisonAsync_LastReportOverAWeekOld_Regenerates()
    {
        var comparisons = new FakeComparisons { Latest = MakeComparison(newCount: 2) };
        var reporting = new FakeReporting
        {
            LastReport = new WeeklyReportRow { Id = Guid.NewGuid(), GeneratedAt = DateTimeOffset.UtcNow.AddDays(-8) }
        };
        var svc = BuildService(comparisons, reporting);

        await svc.ProcessComparisonAsync(OrgId, WebsiteId);

        reporting.SavedReports.Should().ContainSingle();
    }

    [Fact]
    public async Task ProcessComparisonAsync_PlanWithoutNotificationEmails_SavesTheReportButSendsNoEmail()
    {
        // PLAN-FREE-001: the weekly report stays available in the app; only the paid email delivery is skipped.
        var paidEmail = new FakeEmail(true);
        await BuildService(new FakeComparisons { Latest = MakeComparison(newCount: 1) }, new FakeReporting(), email: paidEmail).ProcessComparisonAsync(OrgId, WebsiteId);
        paidEmail.SendCount.Should().BePositive();

        var reporting = new FakeReporting();
        var freeEmail = new FakeEmail(true);
        await BuildService(new FakeComparisons { Latest = MakeComparison(newCount: 1) }, reporting, email: freeEmail, emailIncluded: false).ProcessComparisonAsync(OrgId, WebsiteId);

        reporting.SavedReports.Should().ContainSingle();
        freeEmail.SendCount.Should().Be(0);
    }

    [Fact]
    public async Task ProcessComparisonAsync_BaselineComparison_ReportSummaryReflectsBaseline()
    {
        var comparisons = new FakeComparisons { Latest = MakeComparison(isBaseline: true, baselineCount: 12) };
        var reporting = new FakeReporting();
        var svc = BuildService(comparisons, reporting);

        await svc.ProcessComparisonAsync(OrgId, WebsiteId);

        reporting.SavedReports.Should().ContainSingle();
        reporting.SavedReports[0].Summary.Should().Contain("Baseline").And.Contain("12");
    }

    // ---- Duplicate prevention ----

    [Fact]
    public async Task ProcessComparisonAsync_WeeklyReport_SecondCallForSameReport_DoesNotResend()
    {
        var comparison = MakeComparison(newCount: 1);
        var comparisons = new FakeComparisons { Latest = comparison };
        var reporting = new FakeReporting();
        var email = new FakeEmail(true);
        var svc = BuildService(comparisons, reporting, email: email);

        await svc.ProcessComparisonAsync(OrgId, WebsiteId);
        var firstSendCount = email.SendCount;

        reporting.LastReport = reporting.SavedReports[0];
        await svc.ProcessComparisonAsync(OrgId, WebsiteId);

        email.SendCount.Should().Be(firstSendCount);
    }

    [Fact]
    public async Task ProcessComparisonAsync_CriticalAlert_SameComparisonTwice_OnlyAlertsOnce()
    {
        var comparisonId = Guid.NewGuid();
        var comparison = MakeComparison(newCount: 1);
        comparison.Id = comparisonId;
        var comparisons = new FakeComparisons
        {
            Latest = comparison,
            Items = new List<ComparisonItemRow> { MakeItem("New", severity: 2) }
        };
        var reporting = new FakeReporting();
        var email = new FakeEmail(true);
        var svc = BuildService(comparisons, reporting, email: email);

        await svc.ProcessComparisonAsync(OrgId, WebsiteId);
        var afterFirst = email.SendCount;
        await svc.ProcessComparisonAsync(OrgId, WebsiteId);

        reporting.ReservedKeys.Count(k => k.Contains($"CriticalAlert:{comparisonId}")).Should().Be(1);
        afterFirst.Should().BeGreaterThan(0);
    }

    // ---- Critical alert rules ----

    [Fact]
    public async Task ProcessComparisonAsync_NewErrorSeverityItem_SendsCriticalAlert()
    {
        var comparison = MakeComparison(newCount: 1);
        var comparisons = new FakeComparisons
        {
            Latest = comparison,
            Items = new List<ComparisonItemRow> { MakeItem("New", severity: 2) }
        };
        var reporting = new FakeReporting();
        var email = new FakeEmail(true);
        var svc = BuildService(comparisons, reporting, email: email);

        await svc.ProcessComparisonAsync(OrgId, WebsiteId);

        reporting.ReservedKeys.Should().Contain(k => k.Contains("CriticalAlert:"));
    }

    [Fact]
    public async Task ProcessComparisonAsync_OnlyWarningSeverityItems_NoCriticalAlert()
    {
        var comparison = MakeComparison(newCount: 1);
        var comparisons = new FakeComparisons
        {
            Latest = comparison,
            Items = new List<ComparisonItemRow> { MakeItem("New", severity: 1) }
        };
        var reporting = new FakeReporting();
        var svc = BuildService(comparisons, reporting);

        await svc.ProcessComparisonAsync(OrgId, WebsiteId);

        reporting.ReservedKeys.Should().NotContain(k => k.Contains("CriticalAlert:"));
    }

    [Fact]
    public async Task ProcessComparisonAsync_UnchangedErrorSeverityItem_NoCriticalAlert()
    {
        var comparison = MakeComparison(unchangedCount: 1);
        var comparisons = new FakeComparisons
        {
            Latest = comparison,
            Items = new List<ComparisonItemRow> { MakeItem("Unchanged", severity: 2) }
        };
        var reporting = new FakeReporting();
        var svc = BuildService(comparisons, reporting);

        await svc.ProcessComparisonAsync(OrgId, WebsiteId);

        reporting.ReservedKeys.Should().NotContain(k => k.Contains("CriticalAlert:"));
    }

    [Fact]
    public async Task ProcessComparisonAsync_BaselineWithErrorItems_NoCriticalAlert()
    {
        var comparison = MakeComparison(isBaseline: true, baselineCount: 1);
        var comparisons = new FakeComparisons
        {
            Latest = comparison,
            Items = new List<ComparisonItemRow> { MakeItem("Baseline", severity: 2) }
        };
        var reporting = new FakeReporting();
        var svc = BuildService(comparisons, reporting);

        await svc.ProcessComparisonAsync(OrgId, WebsiteId);

        reporting.ReservedKeys.Should().NotContain(k => k.Contains("CriticalAlert:"));
    }

    [Fact]
    public async Task ProcessComparisonAsync_UserOptedOutOfCriticalAlerts_NotSentToThem()
    {
        var comparison = MakeComparison(newCount: 1);
        var comparisons = new FakeComparisons
        {
            Latest = comparison,
            Items = new List<ComparisonItemRow> { MakeItem("New", severity: 2) }
        };
        var reporting = new FakeReporting();
        var preferences = new FakePreferences { CriticalAlertsEnabled = false };
        var svc = BuildService(comparisons, reporting, preferences: preferences);

        await svc.ProcessComparisonAsync(OrgId, WebsiteId);

        reporting.ReservedKeys.Should().NotContain(k => k.Contains("CriticalAlert:"));
    }

    // ---- Email failure/retry ----

    [Fact]
    public async Task ProcessComparisonAsync_EmailSendFails_MarksDeliveryFailed_NotDelivered()
    {
        var comparisons = new FakeComparisons { Latest = MakeComparison(newCount: 1) };
        var reporting = new FakeReporting();
        var email = new FakeEmail(false);
        var svc = BuildService(comparisons, reporting, email: email);

        await svc.ProcessComparisonAsync(OrgId, WebsiteId);

        reporting.FailedDeliveryIds.Should().NotBeEmpty();
        reporting.DeliveredIds.Should().BeEmpty();
    }

    [Fact]
    public async Task ProcessComparisonAsync_EmailSendSucceeds_MarksDelivered()
    {
        var comparisons = new FakeComparisons { Latest = MakeComparison(newCount: 1) };
        var reporting = new FakeReporting();
        var email = new FakeEmail(true);
        var svc = BuildService(comparisons, reporting, email: email);

        await svc.ProcessComparisonAsync(OrgId, WebsiteId);

        reporting.DeliveredIds.Should().NotBeEmpty();
        reporting.FailedDeliveryIds.Should().BeEmpty();
    }

    // ---- Resilience ----

    [Fact]
    public async Task ProcessComparisonAsync_NoLatestComparison_DoesNothing_NeverThrows()
    {
        var comparisons = new FakeComparisons { Latest = null };
        var svc = BuildService(comparisons, new FakeReporting());

        var act = async () => await svc.ProcessComparisonAsync(OrgId, WebsiteId);

        await act.Should().NotThrowAsync();
    }

    [Fact]
    public async Task ProcessComparisonAsync_RepositoryThrows_NeverPropagates()
    {
        var comparisons = new FakeComparisons { Latest = MakeComparison(newCount: 1), ThrowOnGetItems = true };
        var svc = BuildService(comparisons, new FakeReporting());

        var act = async () => await svc.ProcessComparisonAsync(OrgId, WebsiteId);

        await act.Should().NotThrowAsync();
    }

    // ---- helpers/fakes ----

    private static ComparisonItemRow MakeItem(string classification, int severity) => new()
    {
        Source = "Seo", FindingId = Guid.NewGuid(), Fingerprint = "fp", RuleCode = "SEO_BROKEN_PAGE",
        Classification = classification, Severity = severity
    };

    private sealed class FakeComparisons : ICrawlComparisonRepository
    {
        public ComparisonSummaryRow? Latest { get; set; }
        public List<ComparisonItemRow> Items { get; set; } = new();
        public bool ThrowOnGetItems { get; set; }

        public Task<IReadOnlyList<CurrentFindingRow>> GetCurrentFindingsAsync(Guid o, Guid w, Guid j, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<ComparisonSummaryRow?> GetPreviousComparisonAsync(Guid o, Guid w, Guid ex, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<IReadOnlyList<ComparisonItemRow>> GetActiveItemsAsync(Guid comparisonId, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<ComparisonSummaryRow> SaveAsync(Guid o, Guid w, Guid j, Guid? p, bool b, IReadOnlyList<ComparisonItemRow> items, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<IReadOnlyList<AbsentFindingStateRow>> GetAbsentFindingStatesAsync(Guid o, Guid w, Guid j, IReadOnlyList<ComparisonItemRow> absent, CancellationToken ct = default) => throw new NotSupportedException();
        public Task ApplyProblemStateAsync(Guid o, Guid w, Guid j, Guid comparisonId, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<ComparisonSummaryRow?> GetLatestAsync(Guid organizationId, Guid websiteId, CancellationToken ct = default) => Task.FromResult(Latest);
        public Task<IReadOnlyList<ComparisonSummaryRow>> ListHistoryAsync(Guid o, Guid w, int limit, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<ComparisonSummaryRow?> GetByIdAsync(Guid o, Guid comparisonId, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<IReadOnlyList<ComparisonItemRow>> GetItemsAsync(Guid comparisonId, string? classification, CancellationToken ct = default)
        {
            if (ThrowOnGetItems) throw new InvalidOperationException("db unavailable");
            return Task.FromResult<IReadOnlyList<ComparisonItemRow>>(Items);
        }
    }

    private sealed class FakeReporting : IReportingRepository
    {
        public WeeklyReportRow? LastReport { get; set; }
        public List<WeeklyReportRow> SavedReports { get; } = new();
        public List<string> ReservedKeys { get; } = new();
        public List<Guid> DeliveredIds { get; } = new();
        public List<Guid> FailedDeliveryIds { get; } = new();

        public Task<WeeklyReportRow?> GetLastReportAsync(Guid organizationId, Guid websiteId, CancellationToken ct = default) =>
            Task.FromResult(LastReport);

        public Task<WeeklyReportRow> SaveReportAsync(Guid organizationId, Guid websiteId, Guid? comparisonId, DateTimeOffset periodStart,
            DateTimeOffset periodEnd, int newCount, int resolvedCount, int regressedCount, int unchangedCount,
            bool hasCriticalIssues, string summary, CancellationToken ct = default)
        {
            var row = new WeeklyReportRow
            {
                Id = Guid.NewGuid(), WebsiteId = websiteId, ComparisonId = comparisonId, PeriodStart = periodStart,
                PeriodEnd = periodEnd, NewCount = newCount, ResolvedCount = resolvedCount, RegressedCount = regressedCount,
                UnchangedCount = unchangedCount, HasCriticalIssues = hasCriticalIssues, Summary = summary,
                GeneratedAt = DateTimeOffset.UtcNow
            };
            SavedReports.Add(row);
            return Task.FromResult(row);
        }

        public Task<IReadOnlyList<WeeklyReportRow>> ListReportsAsync(Guid o, Guid w, int limit, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<WeeklyReportRow?> GetReportByIdAsync(Guid o, Guid reportId, CancellationToken ct = default) => throw new NotSupportedException();

        public Task<Guid?> TryReserveDeliveryAsync(Guid organizationId, Guid websiteId, Guid userId, ReportDeliveryType type,
            string dedupKey, Guid? weeklyReportId, Guid? comparisonId, CancellationToken ct = default)
        {
            var fullKey = $"{userId}:{dedupKey}";
            if (ReservedKeys.Contains(fullKey)) return Task.FromResult<Guid?>(null);
            ReservedKeys.Add(fullKey);
            return Task.FromResult<Guid?>(Guid.NewGuid());
        }

        public Task MarkDeliveredAsync(Guid deliveryId, string? providerMessageId, CancellationToken ct = default)
        {
            DeliveredIds.Add(deliveryId);
            return Task.CompletedTask;
        }

        public Task MarkFailedAsync(Guid deliveryId, string error, CancellationToken ct = default)
        {
            FailedDeliveryIds.Add(deliveryId);
            return Task.CompletedTask;
        }

        public Task<IReadOnlyList<DeliveryStatusDto>> ListDeliveriesForReportAsync(Guid o, Guid reportId, CancellationToken ct = default) => throw new NotSupportedException();
    }

    private sealed class FakePreferences : INotificationPreferenceRepository
    {
        public bool WeeklyReportEnabled { get; set; } = true;
        public bool CriticalAlertsEnabled { get; set; } = true;

        public Task<NotificationPreferenceRow> GetAsync(Guid organizationId, Guid userId, CancellationToken ct = default) =>
            Task.FromResult(new NotificationPreferenceRow { UserId = userId, WeeklyReportEnabled = WeeklyReportEnabled, CriticalAlertsEnabled = CriticalAlertsEnabled });

        public Task<NotificationPreferenceRow> UpsertAsync(Guid o, Guid userId, bool w, bool c, CancellationToken ct = default) => throw new NotSupportedException();
    }

    private sealed class FakeOrganizations : IOrganizationRepository
    {
        public Task AddAsync(Organization organization, CancellationToken ct = default) => throw new NotSupportedException();
        public Task AddMemberAsync(OrganizationUser membership, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<Organization?> GetByIdAsync(Guid id, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<IReadOnlyList<OrganizationListRow>> ListForUserAsync(Guid userId, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<int?> GetMemberRoleAsync(Guid organizationId, Guid userId, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<IReadOnlyList<MemberRow>> GetMembersAsync(Guid organizationId, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<MemberRow>>(new List<MemberRow> { new() { UserId = UserId, Email = "member@example.com", DisplayName = "Member", Role = 0 } });
        public Task UpdateMemberRoleAsync(Guid organizationId, Guid userId, int role, CancellationToken ct = default) => throw new NotSupportedException();
        public Task RemoveMemberAsync(Guid organizationId, Guid userId, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<int> CountByRoleAsync(Guid organizationId, int role, CancellationToken ct = default) => throw new NotSupportedException();
    }

    private sealed class FakeWebsites : IWebsiteRepository
    {
        public Task AddAsync(Website website, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<IReadOnlyList<WebsiteRow>> ListAsync(Guid o, bool a, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<WebsiteRow?> GetAsync(Guid organizationId, Guid websiteId, CancellationToken ct = default) =>
            Task.FromResult<WebsiteRow?>(new WebsiteRow { Id = websiteId, OrganizationId = organizationId, Name = "example.com", Url = "https://example.com" });
        public Task<bool> UrlExistsAsync(Guid o, string u, Guid? e, CancellationToken ct = default) => throw new NotSupportedException();
        public Task UpdateAsync(Guid o, Guid w, string n, string u, int s, int v, CancellationToken ct = default) => throw new NotSupportedException();
        public Task UpdateVerificationStatusAsync(Guid o, Guid w, int v, CancellationToken ct = default) => throw new NotSupportedException();
        public Task UpdateRenderModeAsync(Guid o, Guid w, int r, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<int> CountActiveAsync(Guid o, CancellationToken ct = default) => throw new NotSupportedException();
        public Task DeleteAsync(Guid o, Guid w, CancellationToken ct = default) => throw new NotSupportedException();
    }

    private sealed class FakeEmail : IEmailSender
    {
        private readonly bool _succeeds;
        public int SendCount { get; private set; }
        public FakeEmail(bool succeeds) => _succeeds = succeeds;

        public Task<EmailSendResult> SendAsync(EmailMessage message, CancellationToken ct = default)
        {
            SendCount++;
            return Task.FromResult(_succeeds
                ? new EmailSendResult(true, "msg-" + SendCount, null)
                : new EmailSendResult(false, null, "provider rejected"));
        }
    }
}

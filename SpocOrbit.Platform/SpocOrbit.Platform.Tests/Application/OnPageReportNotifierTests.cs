using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using SpocOrbit.Platform.Application.Configuration;
using SpocOrbit.Platform.Application.Models.AuditHistory;
using SpocOrbit.Platform.Application.Models.AuditNotifications;
using SpocOrbit.Platform.Application.Models.Notifications;
using SpocOrbit.Platform.Application.Models.OnPageReports;
using SpocOrbit.Platform.Application.Models.Organizations;
using SpocOrbit.Platform.Application.Ports.Out;
using SpocOrbit.Platform.Application.Services;
using SpocOrbit.Platform.Domain.Abstractions;
using SpocOrbit.Platform.Domain.Entities.Identity;
using SpocOrbit.Platform.Domain.Enum;
using SpocOrbit.Platform.Domain.Exceptions;
using SpocOrbit.Platform.Tests.TestSupport;
using Xunit;

namespace SpocOrbit.Platform.Tests.Application;

/// <summary>DG-ON-014: "notify me when ready" (one email per report/export, honours the member's preference, never throws) and sharing a report with teammates
/// (members only, completed reports only, no outside address, encoded message, one share per day). In-memory fakes, no DB or mail provider.</summary>
public sealed class OnPageReportNotifierTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 12, 9, 24, 0, TimeSpan.Zero);

    private readonly Guid _org = Guid.NewGuid();
    private readonly Guid _site = Guid.NewGuid();
    private readonly Guid _sender = Guid.NewGuid();
    private readonly Guid _mate = Guid.NewGuid();
    private readonly Guid _reportId = Guid.NewGuid();
    private readonly FakeDeliveries _deliveries = new();
    private readonly FakeEmail _email = new();
    private readonly FakePreferences _prefs = new();
    private readonly FakeMembers _members;
    private readonly FakeReports _reports = new();

    public OnPageReportNotifierTests()
    {
        _members = new FakeMembers(
            new MemberRow { UserId = _sender, Email = "owner@example.com", DisplayName = "Olga Owner", Role = 3 },
            new MemberRow { UserId = _mate, Email = "mate@example.com", DisplayName = "Mia Mate", Role = 1 });
        _reports.Rows.Add(new OnPageReportRow { Id = _reportId, OrganizationId = _org, WebsiteId = _site, Name = "Audit <Report>", Status = "Completed" });
    }

    private OnPageReportNotifier Notifier(bool emailIncluded = true) =>
        new(_deliveries, _members, _prefs, _reports, new FakeWebsiteRepo(_org, _site), _email, new FixedClock(),
            new OnPageReportExportOptions { FrontendUrl = "https://app.example.com/" }, NullLogger<OnPageReportNotifier>.Instance,
            new FakeEntitlements(emailIncluded));

    // ---------------- notify me when ready ----------------

    [Fact]
    public async Task ReportFinished_SendsOneEmailToTheRequester_WithAnEncodedNameAndLink_AndNeverTwice()
    {
        var notifier = Notifier();
        var id = Guid.NewGuid();

        await notifier.NotifyReportFinishedAsync(_org, _site, id, "Audit <Report>", _sender, true);
        await notifier.NotifyReportFinishedAsync(_org, _site, id, "Audit <Report>", _sender, true);

        var mail = _email.Sent.Should().ContainSingle().Subject;
        mail.ToEmail.Should().Be("owner@example.com");
        mail.Subject.Should().Contain("ready");
        mail.HtmlBody.Should().Contain("&lt;Report&gt;").And.NotContain("<Report>").And.Contain($"https://app.example.com/on-page-seo/reports/{id}?websiteId={_site}");
        _deliveries.Delivered.Should().HaveCount(1);
    }

    [Fact]
    public async Task ReportFinished_RespectsTheMembersEmailPreference()
    {
        _prefs.Disabled.Add(_sender);

        await Notifier().NotifyReportFinishedAsync(_org, _site, Guid.NewGuid(), "Report", _sender, true);

        _email.Sent.Should().BeEmpty();
        _deliveries.Reserved.Should().BeEmpty();
    }

    [Fact]
    public async Task ExportFailed_IsMailedAsAFailure_AndAMailProviderFailureIsRecordedNotThrown()
    {
        _email.Fail = true;

        var act = () => Notifier().NotifyExportFinishedAsync(_org, _site, Guid.NewGuid(), "Export", _sender, false);

        await act.Should().NotThrowAsync();
        _deliveries.Failed.Should().HaveCount(1);
        _deliveries.Delivered.Should().BeEmpty();
    }

    // ---------------- share ----------------

    [Fact]
    public async Task Share_WithATeammate_SendsALinkAndAnEncodedMessage_AndARepeatTheSameDayIsSkipped()
    {
        var notifier = Notifier();
        var input = new OnPageReportShareInput(new[] { "MATE@example.com" }, "Please <b>review</b>");

        var first = await notifier.ShareAsync(_org, _sender, _reportId, input);
        var again = await notifier.ShareAsync(_org, _sender, _reportId, input);

        first.Should().Be(new OnPageReportShareResultDto(1, 0));
        again.Should().Be(new OnPageReportShareResultDto(0, 1));
        var mail = _email.Sent.Should().ContainSingle().Subject;
        mail.ToEmail.Should().Be("mate@example.com");
        mail.Subject.Should().Contain("Olga Owner");
        mail.HtmlBody.Should().Contain("&lt;b&gt;review&lt;/b&gt;").And.NotContain("<b>review</b>").And.Contain($"/on-page-seo/reports/{_reportId}?websiteId={_site}");
    }

    [Fact]
    public async Task Share_OnAPlanWithoutNotificationEmails_ThrowsEntitlement_AndSendsNothing()
    {
        // PLAN-FREE-001: sharing uses the paid email provider, so Free gets a 402 instead of an email.
        var act = () => Notifier(emailIncluded: false).ShareAsync(_org, _sender, _reportId, new OnPageReportShareInput(new[] { "mate@example.com" }, null));

        await act.Should().ThrowAsync<EntitlementException>();
        _email.Sent.Should().BeEmpty();
    }

    [Fact]
    public async Task Share_WithSomeoneOutsideTheOrganization_ThrowsValidation_AndSendsNothing()
    {
        var act = () => Notifier().ShareAsync(_org, _sender, _reportId, new OnPageReportShareInput(new[] { "mate@example.com", "stranger@elsewhere.com" }, null));

        await act.Should().ThrowAsync<ValidationException>();
        _email.Sent.Should().BeEmpty();
    }

    [Fact]
    public async Task Share_OnlyWithYourself_ThrowsValidation()
    {
        var act = () => Notifier().ShareAsync(_org, _sender, _reportId, new OnPageReportShareInput(new[] { "owner@example.com" }, null));

        await act.Should().ThrowAsync<ValidationException>();
        _email.Sent.Should().BeEmpty();
    }

    [Fact]
    public async Task Share_ReportNotCompleted_ThrowsConflict_AndAnotherTenantsReportIsNotFound()
    {
        _reports.Rows[0].Status = "Processing";
        var notifier = Notifier();
        var input = new OnPageReportShareInput(new[] { "mate@example.com" }, null);

        var notReady = () => notifier.ShareAsync(_org, _sender, _reportId, input);
        var otherTenant = () => notifier.ShareAsync(Guid.NewGuid(), _sender, _reportId, input);

        await notReady.Should().ThrowAsync<ConflictException>();
        await otherTenant.Should().ThrowAsync<NotFoundException>();
    }

    // ---------------- fakes ----------------

    private sealed class FixedClock : IClock { public DateTimeOffset UtcNow => Now; }

    private sealed class FakeEmail : IEmailSender
    {
        public bool Fail;
        public readonly List<EmailMessage> Sent = new();
        public Task<EmailSendResult> SendAsync(EmailMessage message, CancellationToken ct = default)
        {
            if (Fail) return Task.FromResult(new EmailSendResult(false, null, "provider down"));
            Sent.Add(message);
            return Task.FromResult(new EmailSendResult(true, "msg-1", null));
        }
    }

    private sealed class FakePreferences : IAuditNotificationRepository
    {
        public readonly HashSet<Guid> Disabled = new();
        public Task<AuditNotificationPreferenceRow> GetPreferencesAsync(Guid organizationId, Guid userId, CancellationToken ct = default) =>
            Task.FromResult(new AuditNotificationPreferenceRow { EmailEnabled = !Disabled.Contains(userId) });
        public Task<AuditNotificationPreferenceRow> UpsertPreferencesAsync(Guid organizationId, Guid userId, AuditNotificationPreferenceRow preferences, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<LifecycleCountsRow> GetJobLifecycleCountsAsync(Guid organizationId, Guid crawlJobId, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<CrawlReportSummaryRow?> GetJobReportSummaryAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<IReadOnlyList<CrawlModuleResultRow>> GetJobModuleResultsAsync(Guid organizationId, Guid crawlJobId, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<IReadOnlyList<CrawlReportTopIssueRow>> GetJobTopIssuesAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, int limit, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<IReadOnlyList<RetryableDeliveryRow>> ListRetryableAsync(int maxAttempts, DateTimeOffset failedBefore, int limit, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<bool> TryBeginRetryAsync(Guid deliveryId, int expectedAttempt, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<RowPage<AuditNotificationHistoryRow>> ListHistoryAsync(Guid organizationId, Guid? websiteId, string? status, int page, int pageSize, CancellationToken ct = default) => throw new NotSupportedException();
    }

    /// <summary>Delivery records with the SQL contract that matters here: one reservation per (user, dedupe key).</summary>
    private sealed class FakeDeliveries : IReportingRepository
    {
        public readonly List<(Guid User, string Key)> Reserved = new();
        public readonly List<Guid> Delivered = new();
        public readonly List<Guid> Failed = new();

        public Task<Guid?> TryReserveDeliveryAsync(Guid organizationId, Guid websiteId, Guid userId, ReportDeliveryType type, string dedupKey, Guid? weeklyReportId, Guid? comparisonId, CancellationToken ct = default)
        {
            if (Reserved.Contains((userId, dedupKey))) return Task.FromResult<Guid?>(null);
            Reserved.Add((userId, dedupKey));
            return Task.FromResult<Guid?>(Guid.NewGuid());
        }
        public Task MarkDeliveredAsync(Guid deliveryId, string? providerMessageId, CancellationToken ct = default) { Delivered.Add(deliveryId); return Task.CompletedTask; }
        public Task MarkFailedAsync(Guid deliveryId, string error, CancellationToken ct = default) { Failed.Add(deliveryId); return Task.CompletedTask; }

        public Task<WeeklyReportRow?> GetLastReportAsync(Guid organizationId, Guid websiteId, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<WeeklyReportRow> SaveReportAsync(Guid organizationId, Guid websiteId, Guid? comparisonId, DateTimeOffset periodStart, DateTimeOffset periodEnd, int newCount, int resolvedCount,
            int regressedCount, int unchangedCount, bool hasCriticalIssues, string summary, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<IReadOnlyList<WeeklyReportRow>> ListReportsAsync(Guid organizationId, Guid websiteId, int limit, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<WeeklyReportRow?> GetReportByIdAsync(Guid organizationId, Guid reportId, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<IReadOnlyList<DeliveryStatusDto>> ListDeliveriesForReportAsync(Guid organizationId, Guid weeklyReportId, CancellationToken ct = default) => throw new NotSupportedException();
    }

    private sealed class FakeMembers : IOrganizationRepository
    {
        private readonly MemberRow[] _members;
        public FakeMembers(params MemberRow[] members) => _members = members;
        public Task<IReadOnlyList<MemberRow>> GetMembersAsync(Guid organizationId, CancellationToken ct = default) => Task.FromResult<IReadOnlyList<MemberRow>>(_members);

        public Task AddAsync(Organization organization, CancellationToken ct = default) => throw new NotSupportedException();
        public Task AddMemberAsync(OrganizationUser membership, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<Organization?> GetByIdAsync(Guid id, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<IReadOnlyList<OrganizationListRow>> ListForUserAsync(Guid userId, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<int?> GetMemberRoleAsync(Guid organizationId, Guid userId, CancellationToken ct = default) => throw new NotSupportedException();
        public Task UpdateMemberRoleAsync(Guid organizationId, Guid userId, int role, CancellationToken ct = default) => throw new NotSupportedException();
        public Task RemoveMemberAsync(Guid organizationId, Guid userId, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<int> CountByRoleAsync(Guid organizationId, int role, CancellationToken ct = default) => throw new NotSupportedException();
    }

    /// <summary>Only the organization-filtered lookup the notifier uses.</summary>
    private sealed class FakeReports : IOnPageReportRepository
    {
        public readonly List<OnPageReportRow> Rows = new();
        public Task<OnPageReportRow?> GetAsync(Guid organizationId, Guid reportId, CancellationToken ct = default) =>
            Task.FromResult(Rows.FirstOrDefault(r => r.OrganizationId == organizationId && r.Id == reportId));

        public Task<bool> TryInsertAsync(NewOnPageReport report, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<OnPageReportRow?> GetByIdempotencyKeyAsync(Guid organizationId, Guid requestedBy, string idempotencyKey, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<RowPage<OnPageReportRow>> ListAsync(Guid organizationId, OnPageReportListFilter filter, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<OnPageReportOverviewRow> GetOverviewAsync(Guid organizationId, Guid? websiteId, DateTimeOffset? from, DateTimeOffset? to, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<OnPageReportRow?> TryClaimNextAsync(DateTimeOffset now, TimeSpan lease, int maxAttempts, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<bool> TransitionAsync(Guid reportId, string from, string to, int progressPercent, string historyJson, string? error, DateTimeOffset now, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<bool> CompleteAsync(Guid reportId, string historyJson, OnPageReportFile file, DateTimeOffset expiresAt, DateTimeOffset now, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<IReadOnlyList<OnPageReportRow>> FailExhaustedAsync(DateTimeOffset now, int maxAttempts, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<int> DeleteExpiredFilesAsync(DateTimeOffset now, CancellationToken ct = default) => throw new NotSupportedException();
    }
}

using System.Text;
using System.Text.Json;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using SpocOrbit.Platform.Application.Configuration;
using SpocOrbit.Platform.Application.Models.Billing;
using SpocOrbit.Platform.Application.Models.OnPageReports;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Application.Ports.Out;
using SpocOrbit.Platform.Application.Seo.Reports;
using SpocOrbit.Platform.Application.Services;
using SpocOrbit.Platform.Domain.Abstractions;
using SpocOrbit.Platform.Domain.Constants;
using SpocOrbit.Platform.Domain.Enum;
using SpocOrbit.Platform.Domain.Exceptions;
using SpocOrbit.Platform.Tests.TestSupport;
using Xunit;

namespace SpocOrbit.Platform.Tests.Application;

/// <summary>DG-ON-014 Flow 2: export request rules (dataset, duplicate active export, idempotency, tenant, quota), background generation with transient retry and permanent
/// failure, CSV escaping/UTF-8, download authorization (owner, status, expiry), cancel/archive/retry and file retention that only removes bytes.
/// In-memory fakes, no DB, browser or network.</summary>
public sealed class OnPageReportExportServiceTests
{
    private static readonly DateTimeOffset T0 = new(2026, 11, 12, 9, 24, 0, TimeSpan.Zero);
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);
    private static readonly string[] AllSections = { "summary", "technicalIssues", "metadata", "content", "links", "sitemap", "performance" };

    private readonly Guid _org = Guid.NewGuid();
    private readonly Guid _site = Guid.NewGuid();
    private readonly Guid _user = Guid.NewGuid();
    private readonly FakeReports _reports = new();
    private readonly FakeExports _exports = new();
    private readonly FakeData _data = new();
    private readonly FakePdf _pdf = new();
    private readonly ExportEntitlements _entitlements = new();
    private readonly MutableClock _clock = new();
    private readonly FakeNotifier _notifier = new();
    private readonly OnPageReportRow _report;

    public OnPageReportExportServiceTests()
    {
        _report = AddReport(AllSections);
    }

    private OnPageReportRow AddReport(params string[] sections)
    {
        var config = new OnPageReportStoredConfig(1, "FullOnPage", sections, "Csv", null, null, null, null, null);
        var row = new OnPageReportRow
        {
            Id = Guid.NewGuid(), OrganizationId = _org, WebsiteId = _site, AuditSnapshotId = Guid.NewGuid(), CrawlJobId = Guid.NewGuid(), Name = "Audit Report",
            ReportType = "FullOnPage", ExportFormat = "Csv", ConfigJson = JsonSerializer.Serialize(config, Web), SectionsJson = JsonSerializer.Serialize(sections, Web), Status = "Completed"
        };
        _reports.Rows.Add(row);
        return row;
    }

    private OnPageReportExportService Service() =>
        new(_exports, _reports, _data, new FakeWebsiteRepo(_org, _site), _entitlements, _pdf, _clock,
            new OnPageReportExportOptions { RetryBackoffSeconds = 0 }, NullLogger<OnPageReportExportService>.Instance, _notifier);

    private static OnPageExportRequestInput Pdf(Guid reportId) => new(reportId, "Pdf", null, null);
    private static OnPageExportRequestInput Csv(Guid reportId, string? dataset = "technicalIssues") => new(reportId, "Csv", dataset, null);

    private Task<int> ProcessAsync() => Service().ProcessPendingAsync(TimeSpan.FromMinutes(5), 10);

    // ---------------- request ----------------

    [Fact]
    public async Task Request_Pdf_QueuesExecutiveSummaryAndRecordsUsageOnce()
    {
        var dto = await Service().RequestAsync(_org, _user, Pdf(_report.Id), null);

        dto.Status.Should().Be("Queued");
        dto.Format.Should().Be("Pdf");
        dto.Dataset.Should().Be("ExecutiveSummary");
        dto.DownloadAvailable.Should().BeFalse();
        _entitlements.Recorded.Should().Equal(1);
    }

    [Fact]
    public async Task Request_CsvWithoutDataset_DefaultsToTheDetailedIssueAndPageData()
    {
        var dto = await Service().RequestAsync(_org, _user, Csv(_report.Id, null), null);

        dto.Dataset.Should().Be("IssuesAndPages");
        dto.Format.Should().Be("Csv");
    }

    [Fact]
    public async Task Request_CsvWithoutDatasetOnAReportWithNothingToExport_ThrowsValidation()
    {
        var summaryOnly = AddReport("summary");

        var act = () => Service().RequestAsync(_org, _user, Csv(summaryOnly.Id, null), null);

        await act.Should().ThrowAsync<ValidationException>();
        _exports.Rows.Should().BeEmpty();
    }

    [Fact]
    public async Task Get_PendingExport_ShowsEstimatedSecondsAndTheSizeOfRecentSimilarExports()
    {
        var service = Service();
        var first = await service.RequestAsync(_org, _user, Csv(_report.Id), null);
        await ProcessAsync();
        var done = await service.GetAsync(_org, first.Id);
        var second = await service.RequestAsync(_org, _user, Csv(_report.Id), null);

        var pending = await service.GetAsync(_org, second.Id);

        pending.EstimatedSeconds.Should().BePositive();
        pending.EstimatedSizeBytes.Should().Be(done.SizeBytes);
        done.EstimatedSeconds.Should().BeNull("a finished export has an actual size, not an estimate");
    }

    // ---------------- notify me when ready ----------------

    [Fact]
    public async Task Process_Completed_NotifiesTheRequester_AndFailureNotifiesToo()
    {
        var service = Service();
        var ok = await service.RequestAsync(_org, _user, Pdf(_report.Id), null);
        await ProcessAsync();
        _data.Failure = new ValidationException(new Dictionary<string, string[]> { ["report"] = new[] { "bad configuration" } });
        var bad = await service.RequestAsync(_org, _user, Csv(_report.Id), null);
        await ProcessAsync();

        _notifier.Exports.Should().Equal((ok.Id, _user, true), (bad.Id, _user, false));
    }

    [Fact]
    public async Task Request_CsvDatasetNotInReport_ThrowsValidation()
    {
        var narrow = AddReport("summary", "metadata");

        var act = () => Service().RequestAsync(_org, _user, Csv(narrow.Id, "links"), null);

        await act.Should().ThrowAsync<ValidationException>();
    }

    [Fact]
    public async Task Request_ActiveDuplicate_ReturnsExistingExportAndMetersOnce()
    {
        var service = Service();
        var first = await service.RequestAsync(_org, _user, Csv(_report.Id), null);
        var second = await service.RequestAsync(_org, _user, Csv(_report.Id), null);

        second.Id.Should().Be(first.Id);
        _exports.Rows.Should().HaveCount(1);
        _entitlements.Recorded.Should().Equal(1);
    }

    [Fact]
    public async Task Request_SameIdempotencyKeyAfterCompletion_ReturnsExistingInsteadOfNewExport()
    {
        var service = Service();
        var first = await service.RequestAsync(_org, _user, Pdf(_report.Id), "key-1");
        await ProcessAsync();

        var again = await service.RequestAsync(_org, _user, Pdf(_report.Id), "key-1");

        again.Id.Should().Be(first.Id);
        _exports.Rows.Should().HaveCount(1);
    }

    [Fact]
    public async Task Request_ReportOfAnotherTenant_ThrowsNotFound()
    {
        var act = () => Service().RequestAsync(Guid.NewGuid(), _user, Pdf(_report.Id), null);

        await act.Should().ThrowAsync<NotFoundException>();
        _exports.Rows.Should().BeEmpty();
    }

    [Fact]
    public async Task Request_QuotaReached_ThrowsEntitlement_AndQueuesNothing()
    {
        _entitlements.BlockLimit = true;

        var act = () => Service().RequestAsync(_org, _user, Pdf(_report.Id), null);

        await act.Should().ThrowAsync<EntitlementException>();
        _exports.Rows.Should().BeEmpty();
        _entitlements.Recorded.Should().BeEmpty();
    }

    // ---------------- processing ----------------

    [Fact]
    public async Task Process_Csv_CompletesWithEscapedUtf8FileAndPlanBoundExpiry()
    {
        _entitlements.RetentionDays = 7;
        var service = Service();
        var export = await service.RequestAsync(_org, _user, Csv(_report.Id), null);

        (await ProcessAsync()).Should().Be(1);

        var done = await service.GetAsync(_org, export.Id);
        done.Status.Should().Be("Completed");
        done.DownloadAvailable.Should().BeTrue();
        done.ExpiresAt.Should().Be(T0.AddDays(7)); // the plan limit (7) shortens the 30-day default
        (await service.GetStatusAsync(_org, export.Id)).History.Select(h => h.Status).Should().ContainInOrder("Queued", "Processing", "Finalizing", "Completed");

        var file = await service.DownloadAsync(_org, export.Id);
        file.ContentType.Should().StartWith("text/csv");
        file.Bytes.Take(3).Should().Equal(new byte[] { 0xEF, 0xBB, 0xBF }); // UTF-8 BOM
        var csv = Encoding.UTF8.GetString(file.Bytes);
        csv.Should().Contain("\"Missing \"\"alt\"\", text\"").And.Contain("\"line1\nline2\"");
    }

    [Fact]
    public async Task Process_TransientFailure_RetriesUntilAttemptLimit_ThenFailsAndReversesUsageOnce()
    {
        _data.Failure = new TimeoutException("database timeout");
        var service = Service();
        var export = await service.RequestAsync(_org, _user, Csv(_report.Id), null);

        await ProcessAsync();

        _data.Calls.Should().Be(3); // MaxAttempts
        var failed = await service.GetAsync(_org, export.Id);
        failed.Status.Should().Be("Failed");
        failed.Attempts.Should().Be(3);
        _exports.Rows.Single().ErrorKind.Should().Be("Transient");
        _entitlements.Recorded.Should().Equal(1, -1);
    }

    [Fact]
    public async Task Process_PermanentFailure_FailsWithoutRetry_AndReversesUsage()
    {
        _data.Failure = new ValidationException(new Dictionary<string, string[]> { ["report"] = new[] { "bad configuration" } });
        var service = Service();
        var export = await service.RequestAsync(_org, _user, Csv(_report.Id), null);

        await ProcessAsync();

        _data.Calls.Should().Be(1);
        var failed = await service.GetAsync(_org, export.Id);
        failed.Status.Should().Be("Failed");
        failed.Error.Should().NotBeNullOrEmpty();
        _exports.Rows.Single().ErrorKind.Should().Be("Permanent");
        _entitlements.Recorded.Should().Equal(1, -1);
    }

    // ---------------- download authorization ----------------

    [Fact]
    public async Task Download_Completed_ReturnsPdfFile()
    {
        var service = Service();
        var export = await service.RequestAsync(_org, _user, Pdf(_report.Id), null);
        await ProcessAsync();

        var file = await service.DownloadAsync(_org, export.Id);

        file.ContentType.Should().Be("application/pdf");
        file.FileName.Should().EndWith(".pdf");
        file.Bytes.Take(4).Should().Equal(Encoding.ASCII.GetBytes("%PDF"));
        _exports.Rows.Single().DownloadCount.Should().Be(1);
    }

    [Fact]
    public async Task Download_ExportOfAnotherTenant_ThrowsNotFound()
    {
        var service = Service();
        var export = await service.RequestAsync(_org, _user, Pdf(_report.Id), null);
        await ProcessAsync();

        var act = () => service.DownloadAsync(Guid.NewGuid(), export.Id);

        await act.Should().ThrowAsync<NotFoundException>();
    }

    [Fact]
    public async Task Download_NotCompleted_ThrowsConflict()
    {
        var service = Service();
        var export = await service.RequestAsync(_org, _user, Pdf(_report.Id), null);

        var act = () => service.DownloadAsync(_org, export.Id);

        await act.Should().ThrowAsync<ConflictException>().WithMessage("*Queued*");
    }

    [Fact]
    public async Task Download_AfterExpiry_ThrowsConflict()
    {
        var service = Service();
        var export = await service.RequestAsync(_org, _user, Pdf(_report.Id), null);
        await ProcessAsync();
        _clock.Now = T0.AddDays(31);

        var act = () => service.DownloadAsync(_org, export.Id);

        await act.Should().ThrowAsync<ConflictException>().WithMessage("*expired*");
        (await service.GetAsync(_org, export.Id)).DownloadAvailable.Should().BeFalse();
    }

    // ---------------- cancel / archive / retry ----------------

    [Fact]
    public async Task Cancel_Queued_CancelsAndReversesUsageOnce()
    {
        var service = Service();
        var export = await service.RequestAsync(_org, _user, Pdf(_report.Id), null);

        (await service.CancelAsync(_org, export.Id)).Status.Should().Be("Cancelled");
        (await service.CancelAsync(_org, export.Id)).Status.Should().Be("Cancelled"); // idempotent

        _entitlements.Recorded.Should().Equal(1, -1);
        (await ProcessAsync()).Should().Be(0); // a cancelled export is never generated
    }

    [Fact]
    public async Task Archive_Completed_RemovesFileButKeepsRecord()
    {
        var service = Service();
        var export = await service.RequestAsync(_org, _user, Pdf(_report.Id), null);
        await ProcessAsync();

        var archived = await service.ArchiveAsync(_org, export.Id);

        archived.Status.Should().Be("Archived");
        archived.DownloadAvailable.Should().BeFalse();
        _exports.Rows.Should().HaveCount(1);
        _exports.Bytes.Should().BeEmpty();
        (await service.ArchiveAsync(_org, export.Id)).Status.Should().Be("Archived"); // idempotent
    }

    [Fact]
    public async Task Archive_ActiveExport_ThrowsConflict()
    {
        var service = Service();
        var export = await service.RequestAsync(_org, _user, Pdf(_report.Id), null);

        var act = () => service.ArchiveAsync(_org, export.Id);

        await act.Should().ThrowAsync<ConflictException>();
    }

    [Fact]
    public async Task Retry_FailedExport_QueuesNewExport_AndOtherStatesAreRejected()
    {
        _data.Failure = new ValidationException(new Dictionary<string, string[]> { ["report"] = new[] { "bad configuration" } });
        var service = Service();
        var failed = await service.RequestAsync(_org, _user, Csv(_report.Id), null);
        await ProcessAsync();
        _data.Failure = null;

        var retried = await service.RetryAsync(_org, _user, failed.Id);

        retried.Id.Should().NotBe(failed.Id);
        retried.Status.Should().Be("Queued");
        _exports.Rows.Should().HaveCount(2);
        var notFailed = () => service.RetryAsync(_org, _user, retried.Id);
        await notFailed.Should().ThrowAsync<ConflictException>();
    }

    // ---------------- retention ----------------

    [Fact]
    public async Task Cleanup_RemovesOnlyExpiredFileBytes_KeepsRecords_AndIsIdempotent()
    {
        var service = Service();
        var older = await service.RequestAsync(_org, _user, Pdf(_report.Id), null);
        await ProcessAsync();                                   // expires T0 + 30 days
        _clock.Now = T0.AddDays(20);
        var newer = await service.RequestAsync(_org, _user, Csv(_report.Id), null);
        await ProcessAsync();                                   // expires T0 + 50 days
        _clock.Now = T0.AddDays(31);

        (await service.RunCleanupAsync()).Should().Be(1);
        (await service.RunCleanupAsync()).Should().Be(0);       // same day: nothing left, nothing re-run

        _exports.Rows.Should().HaveCount(2);                    // records are kept
        (await service.GetAsync(_org, older.Id)).DownloadAvailable.Should().BeFalse();
        (await service.GetAsync(_org, newer.Id)).DownloadAvailable.Should().BeTrue();
        var act = () => service.DownloadAsync(_org, older.Id);
        await act.Should().ThrowAsync<ConflictException>().WithMessage("*expired*");
        _exports.CleanupRuns.Should().ContainSingle().Which.Should().StartWith("export-cleanup:");
    }

    // ---------------- pure rules ----------------

    [Theory]
    [InlineData(OnPageExportStatus.Queued, OnPageExportStatus.Processing, true)]
    [InlineData(OnPageExportStatus.Processing, OnPageExportStatus.Queued, true)]      // transient retry
    [InlineData(OnPageExportStatus.Finalizing, OnPageExportStatus.Completed, true)]
    [InlineData(OnPageExportStatus.Completed, OnPageExportStatus.Archived, true)]
    [InlineData(OnPageExportStatus.Queued, OnPageExportStatus.Completed, false)]
    [InlineData(OnPageExportStatus.Completed, OnPageExportStatus.Processing, false)]
    [InlineData(OnPageExportStatus.Processing, OnPageExportStatus.Archived, false)]
    public void StateMachine_AllowsOnlyTheDefinedTransitions(OnPageExportStatus from, OnPageExportStatus to, bool allowed) =>
        OnPageExportStateMachine.CanTransition(from, to).Should().Be(allowed);

    [Fact]
    public void Classifier_OnlyShortLivedEnvironmentFailuresAreTransient()
    {
        ExportFailureClassifier.IsTransient(new TimeoutException()).Should().BeTrue();
        ExportFailureClassifier.IsTransient(new IOException("disk")).Should().BeTrue();
        ExportFailureClassifier.IsTransient(new InvalidOperationException("bug")).Should().BeFalse();
        ExportFailureClassifier.IsTransient(new ValidationException(new Dictionary<string, string[]>())).Should().BeFalse();
        ExportFailureClassifier.IsTransient(new IOException("wrapped", new ConflictException("domain"))).Should().BeTrue("the outer IO failure is checked first");
    }

    [Fact]
    public void ExecutiveSummaryHtml_LimitsRowsPerTable_AndEncodesContent()
    {
        var issues = Enumerable.Range(0, 20)
            .Select(i => new ReportTechnicalIssueDto(Guid.NewGuid(), "R-" + i, i == 0 ? "<script>alert(1)</script>" : "Title " + i, null, "Content", "Low", null, null, null, "Open"))
            .ToList();
        var data = FakeData.Report(_report, new OnPageReportSectionDto("technicalIssues", "Technical Issues", "Available", null, 20, 20, issues));

        var html = OnPageReportWriter.ToExecutiveSummaryHtml(data, 5);

        html.Should().Contain("Showing 5 of 20 rows").And.Contain("&lt;script&gt;").And.NotContain("<script>");
        html.Should().NotContain("Title 15");
    }

    // ---------------- fakes ----------------

    private sealed class FakeNotifier : IOnPageReportNotifier
    {
        public readonly List<(Guid Id, Guid User, bool Succeeded)> Exports = new();
        public Task NotifyReportFinishedAsync(Guid organizationId, Guid websiteId, Guid reportId, string reportName, Guid requestedBy, bool succeeded, CancellationToken ct = default) => Task.CompletedTask;
        public Task NotifyExportFinishedAsync(Guid organizationId, Guid websiteId, Guid exportId, string exportName, Guid requestedBy, bool succeeded, CancellationToken ct = default)
        {
            Exports.Add((exportId, requestedBy, succeeded));
            return Task.CompletedTask;
        }
        public Task<OnPageReportShareResultDto> ShareAsync(Guid organizationId, Guid userId, Guid reportId, OnPageReportShareInput input, CancellationToken ct = default) => throw new NotSupportedException();
    }

    private sealed class MutableClock : IClock
    {
        public DateTimeOffset Now = T0;
        public DateTimeOffset UtcNow => Now;
    }

    private sealed class FakePdf : IReportPdfRenderer
    {
        public Task<byte[]> RenderAsync(string html, CancellationToken ct = default) => Task.FromResult(Encoding.ASCII.GetBytes("%PDF-1.4 test document"));
    }

    private sealed class ExportEntitlements : IEntitlementService
    {
        public bool BlockLimit;
        public long? RetentionDays;
        public readonly List<long> Recorded = new();

        public Task<bool> IsFeatureEnabledAsync(Guid organizationId, string featureCode, CancellationToken ct = default) => Task.FromResult(true);
        public Task EnsureWithinLimitAsync(Guid organizationId, string featureCode, long increment = 1, CancellationToken ct = default) =>
            BlockLimit ? throw new EntitlementException(featureCode, 20, 20, "Plan limit reached.") : Task.CompletedTask;
        public Task RecordUsageAsync(Guid organizationId, string featureCode, long delta, Guid? actorUserId = null, string? note = null, CancellationToken ct = default)
        {
            Recorded.Add(delta);
            return Task.CompletedTask;
        }
        public Task<UsageSnapshot> GetSnapshotAsync(Guid organizationId, CancellationToken ct = default) =>
            Task.FromResult(new UsageSnapshot(organizationId, RetentionDays is { } days
                ? new[] { new UsageItem(FeatureCodes.AuditRetentionDays, days, 0, days, true, false) }
                : Array.Empty<UsageItem>()));
    }

    /// <summary>Builds the export data from canned sections. <see cref="Failure"/> makes every build throw (counted in <see cref="Calls"/>).</summary>
    private sealed class FakeData : IOnPageReportDataService
    {
        public Exception? Failure;
        public int Calls;

        public static OnPageReportDataDto Report(OnPageReportRow report, params OnPageReportSectionDto[] sections) =>
            new(1, report.Id, report.Name, report.ReportType, report.ExportFormat, "Example", "https://example.com",
                new OnPageReportAuditContextDto(report.AuditSnapshotId, report.CrawlJobId, "AUD-1", T0, "1.0.0", "10 pages crawled", 10), T0, sections, false);

        public Task<OnPageReportDataDto> BuildForExportAsync(OnPageReportRow report, OnPageReportStoredConfig config, OnPageExportDataset dataset, int maxRows, CancellationToken ct = default)
        {
            Calls++;
            if (Failure is not null) throw Failure;

            object data = dataset == OnPageExportDataset.ExecutiveSummary
                ? new ReportSummaryDto("Example", "https://example.com", report.AuditSnapshotId, T0, "10 pages crawled", 10, 1, new ReportSeverityCountsDto(0, 1, 0, 0), null,
                    Array.Empty<ReportCategoryScoreDto>(), Array.Empty<ReportRecommendationDto>(), Array.Empty<string>())
                : new List<ReportTechnicalIssueDto>
                {
                    new(Guid.NewGuid(), "META-001", "Missing \"alt\", text", "line1\nline2", "Metadata", "High", "https://example.com/a", null, null, "Open")
                };
            return Task.FromResult(Report(report, new OnPageReportSectionDto("technicalIssues", "Technical Issues", "Available", null, 1, 1, data)));
        }

        public Task<OnPageReportDataDto> BuildAsync(OnPageReportRow report, OnPageReportStoredConfig config, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<OnPageReportSectionDto> BuildSectionAsync(OnPageReportRow report, OnPageReportStoredConfig config, OnPageReportSection section, CancellationToken ct = default) => throw new NotSupportedException();
    }

    /// <summary>Only the lookup the export service uses (organization-filtered, like the SQL repository).</summary>
    private sealed class FakeReports : IOnPageReportRepository
    {
        public readonly List<OnPageReportRow> Rows = new();

        public Task<OnPageReportRow?> GetAsync(Guid organizationId, Guid reportId, CancellationToken ct = default) =>
            Task.FromResult(Rows.FirstOrDefault(x => x.OrganizationId == organizationId && x.Id == reportId));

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

    /// <summary>In-memory export store with the SQL repository's contract: unique idempotency key and unique active export per report/format/dataset, compare-and-set transitions,
    /// Finalizing-only completion, not_before on claim, and cleanup that only removes bytes.</summary>
    private sealed class FakeExports : IOnPageReportExportRepository
    {
        public readonly List<OnPageExportRow> Rows = new();
        public readonly Dictionary<Guid, byte[]> Bytes = new();
        public readonly List<string> CleanupRuns = new();
        private readonly Dictionary<Guid, DateTimeOffset?> _notBefore = new();

        private static bool Active(OnPageExportRow r) => r.Status is "Queued" or "Processing" or "Finalizing";

        public Task<bool> TryInsertAsync(NewOnPageExport x, CancellationToken ct = default)
        {
            if (x.IdempotencyKey is not null && Rows.Any(r => r.OrganizationId == x.OrganizationId && r.RequestedBy == x.RequestedBy && r.IdempotencyKey == x.IdempotencyKey)) return Task.FromResult(false);
            if (Rows.Any(r => r.ReportId == x.ReportId && r.Format == x.Format && r.Dataset == x.Dataset && Active(r))) return Task.FromResult(false);
            Rows.Add(new OnPageExportRow
            {
                Id = x.Id, OrganizationId = x.OrganizationId, WebsiteId = x.WebsiteId, ReportId = x.ReportId, ReportName = "Audit Report", ReportType = "FullOnPage", Name = x.Name,
                Format = x.Format, Dataset = x.Dataset, FiltersJson = x.FiltersJson, Status = "Queued", StatusHistoryJson = x.StatusHistoryJson, IdempotencyKey = x.IdempotencyKey,
                RequestedBy = x.RequestedBy, RequestedAt = x.RequestedAt
            });
            return Task.FromResult(true);
        }

        public Task<OnPageExportRow?> GetAsync(Guid organizationId, Guid exportId, CancellationToken ct = default) =>
            Task.FromResult(Rows.FirstOrDefault(r => r.OrganizationId == organizationId && r.Id == exportId));

        public Task<OnPageExportRow?> GetByIdempotencyKeyAsync(Guid organizationId, Guid requestedBy, string idempotencyKey, CancellationToken ct = default) =>
            Task.FromResult(Rows.FirstOrDefault(r => r.OrganizationId == organizationId && r.RequestedBy == requestedBy && r.IdempotencyKey == idempotencyKey));

        public Task<OnPageExportRow?> GetActiveAsync(Guid organizationId, Guid reportId, string format, string dataset, CancellationToken ct = default) =>
            Task.FromResult(Rows.FirstOrDefault(r => r.OrganizationId == organizationId && r.ReportId == reportId && r.Format == format && r.Dataset == dataset && Active(r)));

        public Task<RowPage<OnPageExportRow>> ListAsync(Guid organizationId, OnPageExportListFilter filter, CancellationToken ct = default) => throw new NotSupportedException();

        public Task<OnPageStoredFileRow?> GetFileAsync(Guid organizationId, Guid exportId, CancellationToken ct = default)
        {
            var r = Rows.FirstOrDefault(x => x.OrganizationId == organizationId && x.Id == exportId);
            return Task.FromResult<OnPageStoredFileRow?>(r is null ? null : new OnPageStoredFileRow
            {
                Id = r.Id, OrganizationId = r.OrganizationId, WebsiteId = r.WebsiteId, ReportId = r.ReportId, Status = r.Status, FileName = r.FileName, ContentType = r.ContentType,
                Checksum = r.Checksum, ExpiresAt = r.ExpiresAt, FileDeletedAt = r.FileDeletedAt, FileBytes = Bytes.GetValueOrDefault(r.Id)
            });
        }

        public Task<OnPageStoredFileRow?> GetReportFileAsync(Guid organizationId, Guid reportId, CancellationToken ct = default) => throw new NotSupportedException();

        public Task<long?> GetAverageSizeAsync(Guid organizationId, string format, string dataset, CancellationToken ct = default)
        {
            var sizes = Rows.Where(r => r.OrganizationId == organizationId && r.Format == format && r.Dataset == dataset && r.Status is "Completed" or "Archived" && r.SizeBytes is not null)
                .Select(r => r.SizeBytes!.Value).ToList();
            return Task.FromResult<long?>(sizes.Count == 0 ? null : (long)sizes.Average());
        }

        public Task RecordDownloadAsync(Guid organizationId, Guid exportId, DateTimeOffset now, CancellationToken ct = default)
        {
            Rows.First(r => r.OrganizationId == organizationId && r.Id == exportId).DownloadCount++;
            return Task.CompletedTask;
        }

        public Task<OnPageExportRow?> TryClaimNextAsync(DateTimeOffset now, TimeSpan lease, int maxAttempts, CancellationToken ct = default)
        {
            var row = Rows.OrderBy(r => r.RequestedAt)
                .FirstOrDefault(r => r.Status == "Queued" && (_notBefore.GetValueOrDefault(r.Id) is not { } nb || nb <= now));
            if (row is not null)
            {
                row.Status = "Processing";
                row.AttemptCount++;
                row.StartedAt ??= now;
                _notBefore.Remove(row.Id);
            }
            return Task.FromResult(row);
        }

        public Task<bool> TransitionAsync(Guid exportId, string fromStatus, string toStatus, int progressPercent, string historyJson, string? error, string? errorKind,
            DateTimeOffset? notBefore, DateTimeOffset now, CancellationToken ct = default)
        {
            var row = Rows.FirstOrDefault(r => r.Id == exportId && r.Status == fromStatus);
            if (row is null) return Task.FromResult(false);
            row.Status = toStatus;
            row.ProgressPercent = progressPercent;
            row.StatusHistoryJson = historyJson;
            row.Error = error;
            row.ErrorKind = errorKind;
            _notBefore[exportId] = notBefore;
            if (toStatus is "Completed" or "Failed" or "Cancelled") row.CompletedAt = now;
            return Task.FromResult(true);
        }

        public Task<bool> CompleteAsync(Guid exportId, string historyJson, OnPageReportFile file, DateTimeOffset expiresAt, DateTimeOffset now, CancellationToken ct = default)
        {
            var row = Rows.FirstOrDefault(r => r.Id == exportId && r.Status == "Finalizing");
            if (row is null) return Task.FromResult(false);
            row.Status = "Completed";
            row.ProgressPercent = 100;
            row.StatusHistoryJson = historyJson;
            row.Error = null;
            row.ErrorKind = null;
            row.CompletedAt = now;
            row.FileName = file.FileName;
            row.ContentType = file.ContentType;
            row.SizeBytes = file.Bytes.Length;
            row.Checksum = file.Checksum;
            row.HasFile = true;
            row.ExpiresAt = expiresAt;
            Bytes[exportId] = file.Bytes;
            return Task.FromResult(true);
        }

        public Task<IReadOnlyList<OnPageExportRow>> FailExhaustedAsync(DateTimeOffset now, int maxAttempts, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<OnPageExportRow>>(Array.Empty<OnPageExportRow>());

        public Task<bool> TryCancelAsync(Guid organizationId, Guid exportId, string historyJson, DateTimeOffset now, CancellationToken ct = default)
        {
            var row = Rows.FirstOrDefault(r => r.OrganizationId == organizationId && r.Id == exportId && Active(r));
            if (row is null) return Task.FromResult(false);
            row.Status = "Cancelled";
            row.StatusHistoryJson = historyJson;
            row.CompletedAt = now;
            return Task.FromResult(true);
        }

        public Task<bool> ArchiveAsync(Guid organizationId, Guid exportId, string historyJson, DateTimeOffset now, CancellationToken ct = default)
        {
            var row = Rows.FirstOrDefault(r => r.OrganizationId == organizationId && r.Id == exportId && r.Status is "Completed" or "Failed" or "Cancelled");
            if (row is null) return Task.FromResult(false);
            row.Status = "Archived";
            row.StatusHistoryJson = historyJson;
            row.HasFile = false;
            row.FileDeletedAt ??= now;
            row.ArchivedAt = now;
            Bytes.Remove(exportId);
            return Task.FromResult(true);
        }

        public Task<IReadOnlyList<Guid>> ListOrganizationsWithExpiredFilesAsync(DateTimeOffset now, int limit, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<Guid>>(Rows.Where(r => r.HasFile && r.FileDeletedAt is null && r.ExpiresAt < now).Select(r => r.OrganizationId).Distinct().ToList());

        public Task<Guid?> TryBeginCleanupAsync(Guid organizationId, string idempotencyKey, DateTimeOffset now, DateTimeOffset staleBefore, int maxAttempts, CancellationToken ct = default)
        {
            if (CleanupRuns.Contains(idempotencyKey)) return Task.FromResult<Guid?>(null);
            CleanupRuns.Add(idempotencyKey);
            return Task.FromResult<Guid?>(Guid.NewGuid());
        }

        public Task<OnPageExportCleanupBatch> DeleteExpiredFilesAsync(Guid organizationId, DateTimeOffset now, int batchSize, CancellationToken ct = default)
        {
            var expired = Rows.Where(r => r.OrganizationId == organizationId && r.HasFile && r.FileDeletedAt is null && r.ExpiresAt < now).Take(batchSize).ToList();
            foreach (var r in expired)
            {
                r.HasFile = false;
                r.FileDeletedAt = now;
                Bytes.Remove(r.Id); // bytes only: the row stays
            }
            return Task.FromResult(new OnPageExportCleanupBatch(expired.Count, expired.Sum(r => r.SizeBytes ?? 0)));
        }

        public Task CompleteCleanupAsync(Guid runId, int filesRemoved, long bytesFreed, DateTimeOffset now, CancellationToken ct = default) => Task.CompletedTask;
        public Task FailCleanupAsync(Guid runId, string error, DateTimeOffset now, CancellationToken ct = default) => Task.CompletedTask;
    }
}

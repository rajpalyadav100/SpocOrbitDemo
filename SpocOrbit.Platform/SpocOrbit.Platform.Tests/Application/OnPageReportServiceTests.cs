using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.AuditHistory;
using SpocOrbit.Platform.Application.Models.OnPageReports;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Application.Ports.Out;
using SpocOrbit.Platform.Application.Seo.Reports;
using SpocOrbit.Platform.Application.Services;
using SpocOrbit.Platform.Domain.Abstractions;
using SpocOrbit.Platform.Domain.Enum;
using SpocOrbit.Platform.Domain.Exceptions;
using SpocOrbit.Platform.Tests.TestSupport;
using Xunit;

namespace SpocOrbit.Platform.Tests.Application;

/// <summary>DG-ON-014 Flow 1: report type/section rules, status transitions, CSV output (missing metrics never 0), tenant isolation, plan limit, idempotent
/// creation and metering, and background generation (completed with a file, failed with usage compensation). In-memory fakes, no DB, browser or network.</summary>
public sealed class OnPageReportServiceTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 12, 9, 24, 0, TimeSpan.Zero);

    private readonly Guid _org = Guid.NewGuid();
    private readonly Guid _site = Guid.NewGuid();
    private readonly Guid _user = Guid.NewGuid();
    private readonly Guid _snapshot = Guid.NewGuid();
    private readonly FakeReportRepo _repo = new();
    private readonly RecFakeEntitlements _entitlements = new();
    private readonly FakePdf _pdf = new();
    private readonly FakeNotifier _notifier = new();

    private OnPageReportService Service() =>
        new(_repo, new FakeData(), new FakeWebsiteRepo(_org, _site), new FakeHistory(_org, _site, _snapshot), _entitlements, _pdf, new FixedClock(),
            NullLogger<OnPageReportService>.Instance, _notifier);

    private OnPageReportConfig Config(string type = "FullOnPage", string format = "Csv", string[]? sections = null) =>
        new(_site, _snapshot, "On-Page SEO Audit Report", type, sections, format, null, null, null, null, null);

    // ---------------- catalog / state machine / writer (pure) ----------------

    [Fact]
    public void ResolveSections_FullDefaultsToAllSeven_CustomRequiresSelection_AndDisallowedSectionIsRejected()
    {
        OnPageReportCatalog.ResolveSections(OnPageReportType.FullOnPage, null).Sections.Should().HaveCount(7);
        OnPageReportCatalog.ResolveSections(OnPageReportType.Custom, null).Error.Should().NotBeNull();
        OnPageReportCatalog.ResolveSections(OnPageReportType.TechnicalIssues, new[] { "metadata" }).Error.Should().Contain("not available");
        OnPageReportCatalog.ListTypes().Should().HaveCount(9);
    }

    [Theory]
    [InlineData(OnPageReportStatus.Queued, OnPageReportStatus.Processing, true)]
    [InlineData(OnPageReportStatus.Processing, OnPageReportStatus.Finalizing, true)]
    [InlineData(OnPageReportStatus.Finalizing, OnPageReportStatus.Completed, true)]
    [InlineData(OnPageReportStatus.Queued, OnPageReportStatus.Completed, false)]
    [InlineData(OnPageReportStatus.Completed, OnPageReportStatus.Processing, false)]
    [InlineData(OnPageReportStatus.Failed, OnPageReportStatus.Queued, false)]
    public void StateMachine_AllowsOnlyForwardTransitions(OnPageReportStatus from, OnPageReportStatus to, bool allowed) =>
        OnPageReportStateMachine.CanTransition(from, to).Should().Be(allowed);

    [Fact]
    public void ToCsv_MissingMetric_IsWrittenAsUnavailable_NotZero()
    {
        var page = new ReportPerformancePageDto("https://example.com/", "Mobile", "Lab", "PageSpeed", Now, 90m, null, null, 0.03m);
        var section = new OnPageReportSectionDto("performance", "Performance", "Partial", "note", 1, 1,
            new ReportPerformanceDto("PageSpeed", new[] { "FCP" }, new[] { page }));

        var csv = OnPageReportWriter.ToCsv(FakeData.Report(Guid.NewGuid(), section));

        csv.Should().Contain("\"90\",\"Unavailable\",\"Unavailable\",\"0.03\",\"Unavailable\"");
    }

    // ---------------- creation ----------------

    [Fact]
    public async Task Create_ValidRequest_QueuesReportAndRecordsUsageOnce()
    {
        var dto = await Service().CreateAsync(_org, _user, Config(), "key-1");

        dto.Status.Should().Be("Queued");
        dto.AuditRunId.Should().Be(_snapshot);
        dto.Sections.Should().HaveCount(7);
        _entitlements.Recorded.Should().Equal(1);
    }

    [Fact]
    public async Task Create_SameIdempotencyKey_ReturnsExistingReportAndMetersOnce()
    {
        var service = Service();
        var first = await service.CreateAsync(_org, _user, Config(), "key-1");
        var second = await service.CreateAsync(_org, _user, Config(), "key-1");

        second.Id.Should().Be(first.Id);
        _repo.Rows.Should().HaveCount(1);
        _entitlements.Recorded.Should().Equal(1);
    }

    [Fact]
    public async Task Create_AuditOfAnotherTenant_ThrowsNotFound_AndQueuesNothing()
    {
        var act = () => Service().CreateAsync(Guid.NewGuid(), _user, Config(), null);

        await act.Should().ThrowAsync<NotFoundException>();
        _repo.Rows.Should().BeEmpty();
    }

    [Fact]
    public async Task Create_PlanLimitReached_ThrowsEntitlement_AndQueuesNothing()
    {
        _entitlements.BlockLimit = true;

        var act = () => Service().CreateAsync(_org, _user, Config(), null);

        await act.Should().ThrowAsync<EntitlementException>();
        _repo.Rows.Should().BeEmpty();
        _entitlements.Recorded.Should().BeEmpty();
    }

    [Fact]
    public async Task Create_SectionNotAllowedForType_ThrowsValidation()
    {
        var act = () => Service().CreateAsync(_org, _user, Config("TechnicalIssues", sections: new[] { "sitemap" }), null);

        await act.Should().ThrowAsync<ValidationException>();
    }

    [Fact]
    public async Task Get_ReportOfAnotherTenant_ThrowsNotFound()
    {
        var service = Service();
        var created = await service.CreateAsync(_org, _user, Config(), null);

        var act = () => service.GetAsync(Guid.NewGuid(), created.Id);

        await act.Should().ThrowAsync<NotFoundException>();
    }

    // ---------------- generation ----------------

    [Fact]
    public async Task ProcessPending_CsvReport_CompletesWithFileAndRecordedTransitions()
    {
        var service = Service();
        var created = await service.CreateAsync(_org, _user, Config(format: "Csv"), null);

        var processed = await service.ProcessPendingAsync(TimeSpan.FromMinutes(5), 5);

        processed.Should().Be(1);
        var status = await service.GetStatusAsync(_org, created.Id);
        status.Status.Should().Be("Completed");
        status.ProgressPercent.Should().Be(100);
        status.History.Select(h => h.Status).Should().ContainInOrder("Queued", "Processing", "Finalizing", "Completed");
        (await service.GetAsync(_org, created.Id)).File.Should().NotBeNull();
    }

    [Fact]
    public async Task ProcessPending_PdfRenderFails_MarksFailedAndCompensatesUsage()
    {
        _pdf.Fail = true;
        var service = Service();
        var created = await service.CreateAsync(_org, _user, Config(format: "Pdf"), null);

        await service.ProcessPendingAsync(TimeSpan.FromMinutes(5), 5);

        var report = await service.GetAsync(_org, created.Id);
        report.Status.Should().Be("Failed");
        report.Error.Should().NotBeNullOrEmpty();
        report.File.Should().BeNull();
        _entitlements.Recorded.Should().Equal(1, -1);
    }

    // ---------------- notify me when ready / estimate ----------------

    [Fact]
    public async Task Process_CompletedReport_NotifiesTheRequester_AndStatusShowsAnEstimate()
    {
        var service = Service();
        var created = await service.CreateAsync(_org, _user, Config(), null);
        (await service.GetStatusAsync(_org, created.Id)).EstimatedSeconds.Should().BePositive();

        await service.ProcessPendingAsync(TimeSpan.FromMinutes(5), 5);

        _notifier.Reports.Should().Equal((created.Id, _user, true));
    }

    // ---------------- cancel / overview ----------------

    [Fact]
    public async Task Cancel_QueuedReport_CancelsReversesUsageOnce_AndIsNeverGenerated()
    {
        var service = Service();
        var created = await service.CreateAsync(_org, _user, Config(), null);

        (await service.CancelAsync(_org, created.Id)).Status.Should().Be("Cancelled");
        (await service.CancelAsync(_org, created.Id)).Status.Should().Be("Cancelled"); // idempotent

        _entitlements.Recorded.Should().Equal(1, -1);
        (await service.ProcessPendingAsync(TimeSpan.FromMinutes(5), 5)).Should().Be(0);
    }

    [Fact]
    public async Task Cancel_CompletedReport_ThrowsConflict()
    {
        var service = Service();
        var created = await service.CreateAsync(_org, _user, Config(), null);
        await service.ProcessPendingAsync(TimeSpan.FromMinutes(5), 5);

        var act = () => service.CancelAsync(_org, created.Id);

        await act.Should().ThrowAsync<ConflictException>();
    }

    [Fact]
    public async Task Overview_CountsReportsByState_AndRejectsAnotherTenantsWebsite()
    {
        var service = Service();
        await service.CreateAsync(_org, _user, Config(), "k1");
        await service.CreateAsync(_org, _user, Config(), "k2");
        await service.ProcessPendingAsync(TimeSpan.FromMinutes(5), 5);
        await service.CreateAsync(_org, _user, Config(), "k3");

        var overview = await service.GetOverviewAsync(_org, _site, null, null);

        overview.TotalReports.Should().Be(3);
        overview.Completed.Should().Be(2);
        overview.InProgress.Should().Be(1);
        var act = () => service.GetOverviewAsync(_org, Guid.NewGuid(), null, null);
        await act.Should().ThrowAsync<NotFoundException>();
    }

    // ---------------- fakes ----------------

    private sealed class FakeNotifier : SpocOrbit.Platform.Application.Ports.In.IOnPageReportNotifier
    {
        public readonly List<(Guid Id, Guid User, bool Succeeded)> Reports = new();
        public Task NotifyReportFinishedAsync(Guid organizationId, Guid websiteId, Guid reportId, string reportName, Guid requestedBy, bool succeeded, CancellationToken ct = default)
        {
            Reports.Add((reportId, requestedBy, succeeded));
            return Task.CompletedTask;
        }
        public Task NotifyExportFinishedAsync(Guid organizationId, Guid websiteId, Guid exportId, string exportName, Guid requestedBy, bool succeeded, CancellationToken ct = default) => Task.CompletedTask;
        public Task<OnPageReportShareResultDto> ShareAsync(Guid organizationId, Guid userId, Guid reportId, OnPageReportShareInput input, CancellationToken ct = default) => throw new NotSupportedException();
    }

    private sealed class FixedClock : IClock { public DateTimeOffset UtcNow => Now; }

    private sealed class FakePdf : IReportPdfRenderer
    {
        public bool Fail;
        public Task<byte[]> RenderAsync(string html, CancellationToken ct = default) =>
            Fail ? throw new InvalidOperationException("browser crashed") : Task.FromResult(new byte[] { 1, 2, 3 });
    }

    private sealed class FakeData : IOnPageReportDataService
    {
        public static OnPageReportDataDto Report(Guid id, params OnPageReportSectionDto[] sections) =>
            new(1, id, "Report", "FullOnPage", "Csv", "Example", "https://example.com",
                new OnPageReportAuditContextDto(Guid.NewGuid(), Guid.NewGuid(), "AUD-1", Now, "1.0.0", "10 pages crawled", 10), Now, sections, false);

        public Task<OnPageReportDataDto> BuildAsync(OnPageReportRow report, OnPageReportStoredConfig config, CancellationToken ct = default) =>
            Task.FromResult(Report(report.Id, new OnPageReportSectionDto("summary", "Summary", "Available", null, 1, 1,
                new ReportSummaryDto("Example", "https://example.com", report.AuditSnapshotId, Now, "10 pages crawled", 10, 3,
                    new ReportSeverityCountsDto(0, 1, 1, 1), null, Array.Empty<ReportCategoryScoreDto>(), Array.Empty<ReportRecommendationDto>(), Array.Empty<string>()))));

        public Task<OnPageReportSectionDto> BuildSectionAsync(OnPageReportRow report, OnPageReportStoredConfig config, OnPageReportSection section, CancellationToken ct = default) =>
            throw new NotSupportedException();
    }

    /// <summary>Returns the snapshot only for its own tenant and website, like the real service (another tenant's audit is not found).</summary>
    private sealed class FakeHistory : IAuditHistoryService
    {
        private readonly Guid _org, _site, _snapshot;
        public FakeHistory(Guid org, Guid site, Guid snapshot) { _org = org; _site = site; _snapshot = snapshot; }

        public Task<AuditSnapshotDetailDto> GetSnapshotAsync(Guid organizationId, Guid websiteId, Guid snapshotId, CancellationToken ct = default)
        {
            if (organizationId != _org || websiteId != _site || snapshotId != _snapshot) throw new NotFoundException("AuditSnapshot", snapshotId);
            var item = new AuditHistoryItemDto(_snapshot, Guid.NewGuid(), _site, "AUD-20261112-001", "Manual", "Completed", Now, Now, 10, 3, 0, 0, 0, 0, null, "1.0.0", Now);
            return Task.FromResult(new AuditSnapshotDetailDto(item, new SeveritySummaryDto(0, 1, 1, 1), new AuditScoresDto(null, null, null, null, null),
                Array.Empty<CategoryCountDto>(), null, null, Array.Empty<IssueLifecycleEventDto>(), "Available"));
        }

        public Task<AuditMonitoringOverviewDto> GetOverviewAsync(Guid organizationId, Guid websiteId, DateTimeOffset? from, DateTimeOffset? to, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<PagedResult<AuditHistoryItemDto>> ListHistoryAsync(Guid organizationId, Guid websiteId, AuditHistoryFilter filter, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<PagedResult<SnapshotIssueDto>> ListSnapshotIssuesAsync(Guid organizationId, Guid websiteId, Guid snapshotId, SnapshotIssueFilter filter, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<PagedResult<SnapshotPageDto>> ListSnapshotPagesAsync(Guid organizationId, Guid websiteId, Guid snapshotId, int page, int pageSize, string? search, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<PagedResult<SnapshotRecommendationDto>> ListSnapshotRecommendationsAsync(Guid organizationId, Guid websiteId, Guid snapshotId, int page, int pageSize, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<AuditComparisonDto> CompareAsync(Guid organizationId, Guid userId, Guid websiteId, Guid fromSnapshotId, Guid toSnapshotId, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<PagedResult<AuditComparisonListItemDto>> ListComparisonsAsync(Guid organizationId, Guid websiteId, int page, int pageSize, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<AuditComparisonDto> GetComparisonAsync(Guid organizationId, Guid websiteId, Guid comparisonId, string? classification, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<PagedResult<IssueLifecycleItemDto>> ListLifecycleAsync(Guid organizationId, Guid websiteId, LifecycleFilter filter, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<AuditHistoryExportDto> ExportHistoryAsync(Guid organizationId, Guid websiteId, AuditHistoryFilter filter, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<AuditHistoryExportDto> ExportSnapshotAsync(Guid organizationId, Guid websiteId, Guid snapshotId, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<IReadOnlyList<IssueLifecycleEventDto>> GetIssueHistoryAsync(Guid organizationId, Guid websiteId, Guid findingId, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<IssueLifecycleItemDto> UpdateReviewStatusAsync(Guid organizationId, Guid userId, Guid websiteId, Guid findingId, string reviewStatus, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<IssueStatusChangeDto> SetIssueStatusAsync(Guid organizationId, Guid userId, Guid websiteId, IssueStatusTarget target, string status, CancellationToken ct = default) => throw new NotSupportedException();
    }

    /// <summary>In-memory report store with the SQL repository's contract: unique (org, requester, key), compare-and-set transitions, Finalizing-only completion.</summary>
    private sealed class FakeReportRepo : IOnPageReportRepository
    {
        public readonly List<OnPageReportRow> Rows = new();

        public Task<bool> TryInsertAsync(NewOnPageReport r, CancellationToken ct = default)
        {
            if (r.IdempotencyKey is not null && Rows.Any(x => x.OrganizationId == r.OrganizationId && x.RequestedBy == r.RequestedBy && x.IdempotencyKey == r.IdempotencyKey))
            {
                return Task.FromResult(false);
            }
            Rows.Add(new OnPageReportRow
            {
                Id = r.Id, OrganizationId = r.OrganizationId, WebsiteId = r.WebsiteId, AuditSnapshotId = r.AuditSnapshotId, CrawlJobId = r.CrawlJobId, Name = r.Name,
                ReportType = r.ReportType, ExportFormat = r.ExportFormat, ConfigJson = r.ConfigJson, SectionsJson = r.SectionsJson, Status = "Queued",
                StatusHistoryJson = r.StatusHistoryJson, IdempotencyKey = r.IdempotencyKey, RequestedBy = r.RequestedBy, RequestedAt = r.RequestedAt
            });
            return Task.FromResult(true);
        }

        public Task<OnPageReportRow?> GetAsync(Guid organizationId, Guid reportId, CancellationToken ct = default) =>
            Task.FromResult(Rows.FirstOrDefault(x => x.OrganizationId == organizationId && x.Id == reportId));

        public Task<OnPageReportRow?> GetByIdempotencyKeyAsync(Guid organizationId, Guid requestedBy, string idempotencyKey, CancellationToken ct = default) =>
            Task.FromResult(Rows.FirstOrDefault(x => x.OrganizationId == organizationId && x.RequestedBy == requestedBy && x.IdempotencyKey == idempotencyKey));

        public Task<RowPage<OnPageReportRow>> ListAsync(Guid organizationId, OnPageReportListFilter filter, CancellationToken ct = default) =>
            Task.FromResult(new RowPage<OnPageReportRow>(Rows.Where(x => x.OrganizationId == organizationId).ToList(), Rows.Count));

        public Task<OnPageReportOverviewRow> GetOverviewAsync(Guid organizationId, Guid? websiteId, DateTimeOffset? from, DateTimeOffset? to, CancellationToken ct = default)
        {
            var rows = Rows.Where(x => x.OrganizationId == organizationId && (websiteId is null || x.WebsiteId == websiteId)).ToList();
            return Task.FromResult(new OnPageReportOverviewRow
            {
                TotalReports = rows.Count, Completed = rows.Count(x => x.Status == "Completed"), InProgress = rows.Count(x => x.Status is "Queued" or "Processing" or "Finalizing"),
                Failed = rows.Count(x => x.Status == "Failed"), Cancelled = rows.Count(x => x.Status == "Cancelled")
            });
        }

        public Task<OnPageReportRow?> TryClaimNextAsync(DateTimeOffset now, TimeSpan lease, int maxAttempts, CancellationToken ct = default)
        {
            var row = Rows.Where(x => x.Status == "Queued").OrderBy(x => x.RequestedAt).FirstOrDefault();
            if (row is not null)
            {
                row.Status = "Processing";
                row.AttemptCount++;
                row.StartedAt = now;
            }
            return Task.FromResult(row);
        }

        public Task<bool> TransitionAsync(Guid reportId, string from, string to, int progressPercent, string historyJson, string? error, DateTimeOffset now, CancellationToken ct = default)
        {
            var row = Rows.FirstOrDefault(x => x.Id == reportId && x.Status == from);
            if (row is null) return Task.FromResult(false);
            row.Status = to;
            row.ProgressPercent = progressPercent;
            row.StatusHistoryJson = historyJson;
            row.Error = error;
            if (to is "Completed" or "Failed" or "Cancelled") row.CompletedAt = now;
            return Task.FromResult(true);
        }

        public Task<bool> CompleteAsync(Guid reportId, string historyJson, OnPageReportFile file, DateTimeOffset expiresAt, DateTimeOffset now, CancellationToken ct = default)
        {
            var row = Rows.FirstOrDefault(x => x.Id == reportId && x.Status == "Finalizing");
            if (row is null) return Task.FromResult(false);
            row.Status = "Completed";
            row.ProgressPercent = 100;
            row.StatusHistoryJson = historyJson;
            row.CompletedAt = now;
            row.FileName = file.FileName;
            row.ContentType = file.ContentType;
            row.SizeBytes = file.Bytes.Length;
            row.HasFile = true;
            row.ExpiresAt = expiresAt;
            return Task.FromResult(true);
        }

        public Task<IReadOnlyList<OnPageReportRow>> FailExhaustedAsync(DateTimeOffset now, int maxAttempts, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<OnPageReportRow>>(Array.Empty<OnPageReportRow>());

        public Task<int> DeleteExpiredFilesAsync(DateTimeOffset now, CancellationToken ct = default) => Task.FromResult(0);
    }
}

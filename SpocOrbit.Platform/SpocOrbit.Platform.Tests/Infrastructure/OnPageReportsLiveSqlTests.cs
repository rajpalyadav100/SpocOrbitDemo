using FluentAssertions;
using Microsoft.Data.SqlClient;
using SpocOrbit.Platform.Application.Models.OnPageReports;
using SpocOrbit.Platform.Infrastructure.PersistentAdapters.SqlServer.Migrations;
using Xunit;

namespace SpocOrbit.Platform.Tests.Infrastructure;

/// <summary>
/// DG-ON-014 database tests against a real SQL Server (skipped unless SPOCORBIT_TEST_SQLSERVER is set): V049/V050 apply and re-run, foreign keys reject orphans,
/// the unique indexes enforce idempotency and "one active export", the worker claim honours not_before, status changes are compare-and-set, history lists filter,
/// sort and page, and cleanup only clears file bytes. Every test uses its own tenant; the claim tests first take other tests' queued rows out of the queue.
/// </summary>
[Collection(LiveSqlServerCollection.Name)]
public sealed class OnPageReportsLiveSqlTests
{
    private static readonly DateTimeOffset Now = DateTimeOffset.UtcNow;
    private readonly LiveSqlServerFixture _db;

    public OnPageReportsLiveSqlTests(LiveSqlServerFixture db) => _db = db;

    private async Task<Guid> NewReportAsync(SeededTenant t, string? key = null, string name = "Audit report", string status = "Queued", DateTimeOffset? requestedAt = null)
    {
        var id = Guid.NewGuid();
        (await _db.Reports.TryInsertAsync(new NewOnPageReport(id, t.OrganizationId, t.WebsiteId, t.SnapshotId, t.CrawlJobId, name, "FullOnPage", "Csv", "{}", "[]", key,
            Guid.NewGuid(), requestedAt ?? Now, "[]"))).Should().BeTrue();
        if (status != "Queued") await _db.ExecuteAsync("UPDATE dbo.onpage_reports SET status = @s WHERE id = @id", ("@s", status), ("@id", id));
        return id;
    }

    private async Task<Guid> NewExportAsync(SeededTenant t, Guid reportId, string format = "Csv", string dataset = "TechnicalIssues", string? key = null, string name = "Export",
        DateTimeOffset? requestedAt = null)
    {
        var id = Guid.NewGuid();
        (await _db.Exports.TryInsertAsync(new NewOnPageExport(id, t.OrganizationId, t.WebsiteId, reportId, name, format, dataset, "{}", key, Guid.NewGuid(), requestedAt ?? Now, "[]")))
            .Should().BeTrue();
        return id;
    }

    /// <summary>The claim is global (not tenant scoped), so other tests' queued rows are taken out of the queue before a claim test.</summary>
    private Task QuiesceQueueExceptAsync(params Guid[] keep) =>
        _db.ExecuteAsync(
            """
            UPDATE dbo.onpage_reports SET status = N'Cancelled' WHERE status IN (N'Queued', N'Processing', N'Finalizing') AND id NOT IN (SELECT value FROM STRING_SPLIT(@keep, N','));
            UPDATE dbo.onpage_report_exports SET status = N'Cancelled' WHERE status IN (N'Queued', N'Processing', N'Finalizing') AND id NOT IN (SELECT value FROM STRING_SPLIT(@keep, N','));
            """, ("@keep", string.Join(',', keep.Select(k => k.ToString()))));

    private static OnPageReportFile File(string text) =>
        new("report.csv", "text/csv; charset=utf-8", System.Text.Encoding.UTF8.GetBytes(text), Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(text))));

    // ---------------- schema ----------------

    [SqlServerFact]
    public async Task Migrations_V049AndV050_AreApplied_AndTheirScriptsCanBeRunAgainWithoutError()
    {
        (await _db.ScalarAsync<int>("SELECT COUNT(*) FROM dbo.schema_migrations WHERE script_name IN (N'V049__onpage_reports.sql', N'V050__onpage_report_exports.sql')")).Should().Be(2);
        (await _db.ScalarAsync<int>("SELECT COUNT(*) FROM dbo.plan_features WHERE feature_code IN (N'onpage_reports_per_month', N'onpage_report_exports_per_month')")).Should().BeGreaterThan(0);

        foreach (var name in new[] { "V049__onpage_reports.sql", "V050__onpage_report_exports.sql" })
        {
            using var stream = typeof(SqlScriptMigrator).Assembly.GetManifestResourceStream($"SpocOrbit.Platform.Infrastructure.Scripts.SqlServer.{name}")!;
            var sql = new StreamReader(stream).ReadToEnd();
            var rerun = () => _db.ExecuteAsync(sql);
            await rerun.Should().NotThrowAsync($"{name} must be idempotent");
        }
    }

    [SqlServerFact]
    public async Task ForeignKeys_RejectReportsExportsAndCleanupRunsOfUnknownParents()
    {
        var t = await _db.SeedTenantAsync();
        var report = await NewReportAsync(t);

        var orphanReport = () => _db.Reports.TryInsertAsync(new NewOnPageReport(Guid.NewGuid(), Guid.NewGuid(), t.WebsiteId, t.SnapshotId, t.CrawlJobId, "x", "FullOnPage", "Csv", "{}", "[]", null,
            Guid.NewGuid(), Now, "[]"));
        var orphanExport = () => _db.Exports.TryInsertAsync(new NewOnPageExport(Guid.NewGuid(), t.OrganizationId, t.WebsiteId, Guid.NewGuid(), "x", "Csv", "TechnicalIssues", "{}", null, Guid.NewGuid(), Now, "[]"));
        var orphanRun = () => _db.Exports.TryBeginCleanupAsync(Guid.NewGuid(), "export-cleanup:x", Now, Now.AddHours(-1), 3);

        (await orphanReport.Should().ThrowAsync<SqlException>()).Which.Number.Should().Be(547);
        (await orphanExport.Should().ThrowAsync<SqlException>()).Which.Number.Should().Be(547);
        (await orphanRun.Should().ThrowAsync<SqlException>()).Which.Number.Should().Be(547);
        report.Should().NotBeEmpty();
    }

    // ---------------- reports ----------------

    [SqlServerFact]
    public async Task Report_IdempotentInsert_AtomicClaim_CompareAndSetTransitions_AndFileLifecycle()
    {
        var t = await _db.SeedTenantAsync();
        var requester = Guid.NewGuid();
        var id = Guid.NewGuid();
        var created = new NewOnPageReport(id, t.OrganizationId, t.WebsiteId, t.SnapshotId, t.CrawlJobId, "Audit", "FullOnPage", "Csv", "{}", "[]", "key-1", requester, Now, "[]");

        (await _db.Reports.TryInsertAsync(created)).Should().BeTrue();
        (await _db.Reports.TryInsertAsync(created with { Id = Guid.NewGuid() })).Should().BeFalse("the same requester and key is one report");
        (await _db.Reports.GetByIdempotencyKeyAsync(t.OrganizationId, requester, "key-1"))!.Id.Should().Be(id);
        (await _db.Reports.GetAsync(Guid.NewGuid(), id)).Should().BeNull("another tenant does not see it");

        await QuiesceQueueExceptAsync(id);
        var claimed = await _db.Reports.TryClaimNextAsync(Now, TimeSpan.FromMinutes(5), 3);
        claimed!.Id.Should().Be(id);
        claimed.Status.Should().Be("Processing");
        claimed.AttemptCount.Should().Be(1);
        (await _db.Reports.TryClaimNextAsync(Now, TimeSpan.FromMinutes(5), 3)).Should().BeNull("a claimed report is not claimed twice");

        (await _db.Reports.TransitionAsync(id, "Processing", "Finalizing", 80, "[]", null, Now)).Should().BeTrue();
        (await _db.Reports.TransitionAsync(id, "Processing", "Finalizing", 80, "[]", null, Now)).Should().BeFalse("the report is no longer Processing");
        (await _db.Reports.CompleteAsync(id, "[]", File("a,b"), Now.AddDays(30), Now)).Should().BeTrue();
        (await _db.Reports.CompleteAsync(id, "[]", File("a,b"), Now.AddDays(30), Now)).Should().BeFalse("only a Finalizing report completes");

        var done = (await _db.Reports.GetAsync(t.OrganizationId, id))!;
        done.Status.Should().Be("Completed");
        done.HasFile.Should().BeTrue();
        done.SizeBytes.Should().Be(3);
        (await _db.Exports.GetReportFileAsync(t.OrganizationId, id))!.FileBytes.Should().Equal(System.Text.Encoding.UTF8.GetBytes("a,b"));
        (await _db.Exports.GetReportFileAsync(Guid.NewGuid(), id)).Should().BeNull();
    }

    [SqlServerFact]
    public async Task Report_ListFiltersSortsAndPages_AndOverviewCountsByState()
    {
        var t = await _db.SeedTenantAsync();
        await NewReportAsync(t, name: "Alpha report", requestedAt: Now.AddMinutes(-3));
        await NewReportAsync(t, name: "Beta report", status: "Completed", requestedAt: Now.AddMinutes(-2));
        await NewReportAsync(t, name: "Gamma", status: "Failed", requestedAt: Now.AddMinutes(-1));

        var all = await _db.Reports.ListAsync(t.OrganizationId, new OnPageReportListFilter(1, 2, t.WebsiteId, null, null, null, null, null, "name", "asc"));
        all.Total.Should().Be(3);
        all.Items.Select(r => r.Name).Should().Equal("Alpha report", "Beta report");
        (await _db.Reports.ListAsync(t.OrganizationId, new OnPageReportListFilter(2, 2, null, null, null, null, null, null, "name", "asc"))).Items.Select(r => r.Name).Should().Equal("Gamma");
        (await _db.Reports.ListAsync(t.OrganizationId, new OnPageReportListFilter(1, 10, null, "report", "Completed", null, null, null, null, null))).Items.Should().ContainSingle().Which.Name.Should().Be("Beta report");
        (await _db.Reports.ListAsync(Guid.NewGuid(), new OnPageReportListFilter(1, 10, null, null, null, null, null, null, null, null))).Total.Should().Be(0);

        var overview = await _db.Reports.GetOverviewAsync(t.OrganizationId, t.WebsiteId, null, null);
        (overview.TotalReports, overview.Completed, overview.InProgress, overview.Failed, overview.Cancelled).Should().Be((3, 1, 1, 1, 0));
    }

    // ---------------- exports ----------------

    [SqlServerFact]
    public async Task Export_UniqueIndexes_ClaimWaitsForNotBefore_AndTheFileLifecycleIsCompareAndSet()
    {
        var t = await _db.SeedTenantAsync();
        var report = await NewReportAsync(t, status: "Completed");
        var requester = Guid.NewGuid();
        var id = Guid.NewGuid();
        var first = new NewOnPageExport(id, t.OrganizationId, t.WebsiteId, report, "Export", "Csv", "TechnicalIssues", "{}", "k1", requester, Now, "[]");

        (await _db.Exports.TryInsertAsync(first)).Should().BeTrue();
        (await _db.Exports.TryInsertAsync(first with { Id = Guid.NewGuid(), Dataset = "Metadata" })).Should().BeFalse("the same requester and key is one export");
        (await _db.Exports.TryInsertAsync(first with { Id = Guid.NewGuid(), IdempotencyKey = null })).Should().BeFalse("one active export per report, format and dataset");
        (await _db.Exports.TryInsertAsync(first with { Id = Guid.NewGuid(), IdempotencyKey = null, Dataset = "Metadata" })).Should().BeTrue("another dataset is allowed");
        (await _db.Exports.GetActiveAsync(t.OrganizationId, report, "Csv", "TechnicalIssues"))!.Id.Should().Be(id);
        (await _db.Exports.GetAsync(Guid.NewGuid(), id)).Should().BeNull();

        await _db.ExecuteAsync("UPDATE dbo.onpage_report_exports SET status = N'Cancelled' WHERE report_id = @r AND id <> @id", ("@r", report), ("@id", id));
        await QuiesceQueueExceptAsync(id);

        var claimed = (await _db.Exports.TryClaimNextAsync(Now, TimeSpan.FromMinutes(5), 3))!;
        claimed.Id.Should().Be(id);
        claimed.AttemptCount.Should().Be(1);
        (await _db.Exports.TryClaimNextAsync(Now, TimeSpan.FromMinutes(5), 3)).Should().BeNull();

        // a transient failure goes back to the queue with a backoff: it is not claimable until not_before has passed
        (await _db.Exports.TransitionAsync(id, "Processing", "Queued", 0, "[]", "timeout", "Transient", Now.AddHours(1), Now)).Should().BeTrue();
        (await _db.Exports.TryClaimNextAsync(Now, TimeSpan.FromMinutes(5), 3)).Should().BeNull("not_before is in the future");
        var retry = (await _db.Exports.TryClaimNextAsync(Now.AddHours(2), TimeSpan.FromMinutes(5), 3))!;
        retry.Id.Should().Be(id);
        retry.AttemptCount.Should().Be(2);

        (await _db.Exports.TransitionAsync(id, "Finalizing", "Completed", 100, "[]", null, null, null, Now)).Should().BeFalse("the export is Processing, not Finalizing");
        (await _db.Exports.TransitionAsync(id, "Processing", "Finalizing", 80, "[]", null, null, null, Now)).Should().BeTrue();
        (await _db.Exports.CompleteAsync(id, "[]", File("a,b,c"), Now.AddDays(30), Now)).Should().BeTrue();

        var file = (await _db.Exports.GetFileAsync(t.OrganizationId, id))!;
        file.Status.Should().Be("Completed");
        file.FileBytes.Should().Equal(System.Text.Encoding.UTF8.GetBytes("a,b,c"));
        file.Checksum.Should().Be(File("a,b,c").Checksum);
        (await _db.Exports.GetFileAsync(Guid.NewGuid(), id)).Should().BeNull("another tenant cannot read the file");
        await _db.Exports.RecordDownloadAsync(t.OrganizationId, id, Now);
        (await _db.Exports.GetAsync(t.OrganizationId, id))!.DownloadCount.Should().Be(1);
        (await _db.Exports.GetAverageSizeAsync(t.OrganizationId, "Csv", "TechnicalIssues")).Should().Be(5);

        var overview = await _db.Reports.GetOverviewAsync(t.OrganizationId, t.WebsiteId, null, null);
        overview.Downloads.Should().Be(1);
    }

    [SqlServerFact]
    public async Task Export_ListFiltersSortsAndPages_AndHidesArchivedUnlessAsked()
    {
        var t = await _db.SeedTenantAsync();
        var report = await NewReportAsync(t, name: "Quarterly audit", status: "Completed");
        await NewExportAsync(t, report, "Csv", "TechnicalIssues", name: "Alpha csv", requestedAt: Now.AddMinutes(-3));
        await NewExportAsync(t, report, "Pdf", "ExecutiveSummary", name: "Beta pdf", requestedAt: Now.AddMinutes(-2));
        var archived = await NewExportAsync(t, report, "Csv", "Metadata", name: "Gamma csv", requestedAt: Now.AddMinutes(-1));
        await _db.ExecuteAsync("UPDATE dbo.onpage_report_exports SET status = N'Completed' WHERE id = @id", ("@id", archived));
        (await _db.Exports.ArchiveAsync(t.OrganizationId, archived, "[]", Now)).Should().BeTrue();
        (await _db.Exports.ArchiveAsync(t.OrganizationId, archived, "[]", Now)).Should().BeFalse("archive is idempotent at the service level; the row is already Archived");

        OnPageExportListFilter Filter(int page = 1, int size = 10, string? search = null, string? status = null, string? format = null, string? sort = null, string? dir = null,
            bool includeArchived = false, Guid? website = null) =>
            new(page, size, null, search, status, format, null, null, sort, dir, includeArchived, website);

        var visible = await _db.Exports.ListAsync(t.OrganizationId, Filter());
        visible.Total.Should().Be(2);
        (await _db.Exports.ListAsync(t.OrganizationId, Filter(includeArchived: true))).Total.Should().Be(3);
        (await _db.Exports.ListAsync(t.OrganizationId, Filter(status: "Archived"))).Items.Should().ContainSingle().Which.Name.Should().Be("Gamma csv");
        (await _db.Exports.ListAsync(t.OrganizationId, Filter(format: "Pdf"))).Items.Should().ContainSingle().Which.Name.Should().Be("Beta pdf");
        (await _db.Exports.ListAsync(t.OrganizationId, Filter(search: "quarterly"))).Total.Should().Be(2, "the search also matches the report name");
        (await _db.Exports.ListAsync(t.OrganizationId, Filter(website: t.WebsiteId))).Total.Should().Be(2);
        (await _db.Exports.ListAsync(t.OrganizationId, Filter(website: Guid.NewGuid()))).Total.Should().Be(0);
        (await _db.Exports.ListAsync(Guid.NewGuid(), Filter())).Total.Should().Be(0, "another tenant sees nothing");

        var paged = await _db.Exports.ListAsync(t.OrganizationId, Filter(page: 2, size: 1, sort: "name", dir: "asc"));
        paged.Total.Should().Be(2);
        paged.Items.Should().ContainSingle().Which.Name.Should().Be("Beta pdf");
    }

    [SqlServerFact]
    public async Task Export_CancelArchiveAndCleanup_OnlyEverClearFileBytes_AndCleanupRunsOncePerDay()
    {
        var t = await _db.SeedTenantAsync();
        var report = await NewReportAsync(t, status: "Completed");
        var queued = await NewExportAsync(t, report, "Csv", "Links");
        (await _db.Exports.TryCancelAsync(Guid.NewGuid(), queued, "[]", Now)).Should().BeFalse("another tenant cannot cancel it");
        (await _db.Exports.TryCancelAsync(t.OrganizationId, queued, "[]", Now)).Should().BeTrue();
        (await _db.Exports.TryCancelAsync(t.OrganizationId, queued, "[]", Now)).Should().BeFalse("it is no longer active");

        // an export whose file has expired and one that has not
        var expired = await CompletedExportAsync(t, report, "Content", Now.AddDays(-1));
        var current = await CompletedExportAsync(t, report, "Sitemap", Now.AddDays(10));

        (await _db.Exports.ListOrganizationsWithExpiredFilesAsync(Now, 100)).Should().Contain(t.OrganizationId);
        var key = $"export-cleanup:{t.OrganizationId:N}:{Now:yyyyMMdd}";
        var run = await _db.Exports.TryBeginCleanupAsync(t.OrganizationId, key, Now, Now.AddHours(-1), 3);
        run.Should().NotBeNull();
        (await _db.Exports.TryBeginCleanupAsync(t.OrganizationId, key, Now, Now.AddHours(-1), 3)).Should().BeNull("the run is already in progress");

        var batch = await _db.Exports.DeleteExpiredFilesAsync(t.OrganizationId, Now, 100);
        batch.FilesRemoved.Should().Be(1);
        batch.BytesFreed.Should().Be(3);
        await _db.Exports.CompleteCleanupAsync(run!.Value, batch.FilesRemoved, batch.BytesFreed, Now);
        (await _db.Exports.TryBeginCleanupAsync(t.OrganizationId, key, Now, Now.AddHours(-1), 3)).Should().BeNull("a completed day is final");
        (await _db.Exports.DeleteExpiredFilesAsync(t.OrganizationId, Now, 100)).FilesRemoved.Should().Be(0, "cleanup is idempotent");

        // the expired export keeps its record, report and snapshot; only the bytes are gone
        var row = (await _db.Exports.GetAsync(t.OrganizationId, expired))!;
        row.Status.Should().Be("Completed");
        row.HasFile.Should().BeFalse();
        row.FileDeletedAt.Should().NotBeNull();
        (await _db.Exports.GetFileAsync(t.OrganizationId, expired))!.FileBytes.Should().BeNull();
        (await _db.Exports.GetFileAsync(t.OrganizationId, current))!.FileBytes.Should().NotBeNull();
        (await _db.ScalarAsync<int>("SELECT COUNT(*) FROM dbo.seo_audit_snapshots WHERE id = @s", ("@s", t.SnapshotId))).Should().Be(1);
        (await _db.ScalarAsync<int>("SELECT COUNT(*) FROM dbo.onpage_reports WHERE id = @r", ("@r", report))).Should().Be(1);

        // a failed run is retried (up to the attempt limit)
        var failedKey = key + ":failed";
        var failedRun = (await _db.Exports.TryBeginCleanupAsync(t.OrganizationId, failedKey, Now, Now.AddHours(-1), 3))!.Value;
        await _db.Exports.FailCleanupAsync(failedRun, "storage unavailable", Now);
        (await _db.Exports.TryBeginCleanupAsync(t.OrganizationId, failedKey, Now, Now.AddHours(-1), 3)).Should().NotBeNull("a failed run is retried");
        (await _db.ScalarAsync<int>("SELECT attempt_count FROM dbo.onpage_report_cleanup_runs WHERE idempotency_key = @k", ("@k", failedKey))).Should().Be(2);

        // archiving keeps the record and drops the file
        (await _db.Exports.ArchiveAsync(t.OrganizationId, current, "[]", Now)).Should().BeTrue();
        var archivedRow = (await _db.Exports.GetAsync(t.OrganizationId, current))!;
        (archivedRow.Status, archivedRow.HasFile).Should().Be(("Archived", false));
    }

    [SqlServerFact]
    public async Task ExhaustedInFlightRows_AreFailedWithTheHistoryAppended_AndExpiredReportFilesAreCleared()
    {
        var t = await _db.SeedTenantAsync();
        var report = await NewReportAsync(t, status: "Completed");
        var stuckReport = await NewReportAsync(t);
        var stuckExport = await NewExportAsync(t, report, "Pdf", "ExecutiveSummary");
        var past = Now.AddHours(-2);
        // a worker that died on its last attempt: in flight, attempts used up, lease expired
        await _db.ExecuteAsync("UPDATE dbo.onpage_reports SET status = N'Processing', attempt_count = 3, lease_expires_at = @past WHERE id = @id", ("@past", past), ("@id", stuckReport));
        await _db.ExecuteAsync("UPDATE dbo.onpage_report_exports SET status = N'Finalizing', attempt_count = 3, lease_expires_at = @past WHERE id = @id", ("@past", past), ("@id", stuckExport));

        var reports = await _db.Reports.FailExhaustedAsync(Now, 3);
        var exports = await _db.Exports.FailExhaustedAsync(Now, 3);

        reports.Should().Contain(r => r.Id == stuckReport && r.OrganizationId == t.OrganizationId);
        exports.Should().Contain(e => e.Id == stuckExport && e.OrganizationId == t.OrganizationId);
        (await _db.Reports.GetAsync(t.OrganizationId, stuckReport))!.Status.Should().Be("Failed");
        (await _db.Exports.GetAsync(t.OrganizationId, stuckExport))!.Status.Should().Be("Failed");
        (await _db.ScalarAsync<int>("SELECT ISJSON(status_history_json) FROM dbo.onpage_reports WHERE id = @id", ("@id", stuckReport))).Should().Be(1);
        (await _db.ScalarAsync<string>("SELECT status_history_json FROM dbo.onpage_report_exports WHERE id = @id", ("@id", stuckExport)))!.Should().Contain("\"Failed\"");
        (await _db.Reports.FailExhaustedAsync(Now, 3)).Should().NotContain(r => r.Id == stuckReport, "a failed report is not failed twice");

        // a report file past its expiry is cleared (bytes only)
        await _db.ExecuteAsync("UPDATE dbo.onpage_reports SET status = N'Finalizing' WHERE id = @id", ("@id", report));
        (await _db.Reports.CompleteAsync(report, "[]", File("a,b"), Now.AddDays(-1), Now)).Should().BeTrue();
        (await _db.Reports.DeleteExpiredFilesAsync(Now)).Should().BeGreaterThan(0);
        (await _db.Reports.GetAsync(t.OrganizationId, report))!.HasFile.Should().BeFalse();
        (await _db.Reports.GetAsync(t.OrganizationId, report))!.Status.Should().Be("Completed");
    }

    private async Task<Guid> CompletedExportAsync(SeededTenant t, Guid report, string dataset, DateTimeOffset expiresAt)
    {
        var id = await NewExportAsync(t, report, "Csv", dataset);
        await _db.ExecuteAsync("UPDATE dbo.onpage_report_exports SET status = N'Finalizing' WHERE id = @id", ("@id", id));
        (await _db.Exports.CompleteAsync(id, "[]", File("a,b"), expiresAt, Now)).Should().BeTrue();
        return id;
    }
}

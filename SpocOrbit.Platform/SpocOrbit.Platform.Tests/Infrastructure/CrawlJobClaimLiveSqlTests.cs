using FluentAssertions;
using SpocOrbit.Platform.Domain.Entities.Crawling;
using SpocOrbit.Platform.Domain.Exceptions;
using Xunit;

namespace SpocOrbit.Platform.Tests.Infrastructure;

/// <summary>
/// DG-GAP-04B: the crawl job claim against a real SQL Server (skipped unless SPOCORBIT_TEST_SQLSERVER is set). Covers what the in-memory fakes cannot:
/// <c>UPDLOCK, READPAST</c> hands each pending job to exactly one concurrent claimer, an expired lease is reclaimed under a new owner that the old
/// runner can no longer write over, and the unique indexes <c>ux_crawl_jobs_active</c> / <c>ux_crawl_jobs_idem</c> surface as <see cref="ConflictException"/>.
/// </summary>
[Collection(LiveSqlServerCollection.Name)]
public sealed class CrawlJobClaimLiveSqlTests
{
    private const int LeaseSeconds = 300;
    private const int StaleMinutes = 10;
    private readonly LiveSqlServerFixture _db;

    public CrawlJobClaimLiveSqlTests(LiveSqlServerFixture db) => _db = db;

    /// <summary>The claim is global (not tenant scoped), so other tests' active jobs are taken out of the queue before a claim test.</summary>
    private Task QuiesceQueueAsync() =>
        _db.ExecuteAsync("UPDATE dbo.crawl_jobs SET status = 3, error = N'quiesced by test' WHERE status IN (0, 1)");

    private async Task<CrawlJob> AddPendingJobAsync(SeededTenant t, string? key = null)
    {
        var job = new CrawlJob { WebsiteId = t.WebsiteId, OrganizationId = t.OrganizationId, IdempotencyKey = key, RequestedAt = DateTimeOffset.UtcNow };
        await _db.CrawlJobs.AddAsync(job);
        return job;
    }

    [SqlServerFact]
    public async Task ClaimNextPendingAsync_ConcurrentClaimers_ClaimEachPendingJobExactlyOnce()
    {
        await QuiesceQueueAsync();
        var first = await AddPendingJobAsync(await _db.SeedTenantAsync());
        var second = await AddPendingJobAsync(await _db.SeedTenantAsync());

        var claims = await Task.WhenAll(Enumerable.Range(0, 6)
            .Select(_ => _db.CrawlJobs.ClaimNextPendingAsync(DateTimeOffset.UtcNow, LeaseSeconds, StaleMinutes)));

        var claimed = claims.Where(c => c is not null).Select(c => c!).ToList();
        claimed.Select(c => c.Id).Should().BeEquivalentTo(new[] { first.Id, second.Id }, "each pending job goes to exactly one claimer");
        claimed.Should().OnlyContain(c => c.Status == 1 && c.LeaseOwner != null);
    }

    [SqlServerFact]
    public async Task ClaimNextPendingAsync_ExpiredLease_IsReclaimedByANewOwner_AndTheOldOwnerCanNoLongerFinishIt()
    {
        await QuiesceQueueAsync();
        var job = await AddPendingJobAsync(await _db.SeedTenantAsync());

        var original = await _db.CrawlJobs.ClaimNextPendingAsync(DateTimeOffset.UtcNow, LeaseSeconds, StaleMinutes);
        original!.Id.Should().Be(job.Id);
        (await _db.CrawlJobs.ClaimNextPendingAsync(DateTimeOffset.UtcNow, LeaseSeconds, StaleMinutes)).Should().BeNull("the lease is still live");

        await _db.ExecuteAsync("UPDATE dbo.crawl_jobs SET lease_until = DATEADD(MINUTE, -1, SYSDATETIMEOFFSET()) WHERE id = @id", ("@id", job.Id));
        var reclaimed = await _db.CrawlJobs.ClaimNextPendingAsync(DateTimeOffset.UtcNow, LeaseSeconds, StaleMinutes);

        reclaimed!.Id.Should().Be(job.Id);
        reclaimed.LeaseOwner.Should().NotBe(original.LeaseOwner!.Value);
        reclaimed.StartedAt.Should().Be(original.StartedAt, "a reclaim keeps the original start time");
        (await _db.CrawlJobs.TransitionStatusAsync(job.Id, 1, 2, null, DateTimeOffset.UtcNow, null, original.LeaseOwner))
            .Should().Be(0, "the old runner lost the lease");
        (await _db.CrawlJobs.TransitionStatusAsync(job.Id, 1, 2, null, DateTimeOffset.UtcNow, null, reclaimed.LeaseOwner))
            .Should().Be(1);
    }

    [SqlServerFact]
    public async Task ClaimNextPendingAsync_ConcurrentClaimersOfAnExpiredLease_OnlyOneReclaimsTheRequeuedJob()
    {
        // GAP-25: the other half of GAP-15 - a requeued (lease-expired) Running job goes to exactly one of several concurrent runners.
        await QuiesceQueueAsync();
        var job = await AddPendingJobAsync(await _db.SeedTenantAsync());
        var original = await _db.CrawlJobs.ClaimNextPendingAsync(DateTimeOffset.UtcNow, LeaseSeconds, StaleMinutes);
        await _db.ExecuteAsync("UPDATE dbo.crawl_jobs SET lease_until = DATEADD(MINUTE, -1, SYSDATETIMEOFFSET()) WHERE id = @id", ("@id", job.Id));

        var claims = await Task.WhenAll(Enumerable.Range(0, 6)
            .Select(_ => _db.CrawlJobs.ClaimNextPendingAsync(DateTimeOffset.UtcNow, LeaseSeconds, StaleMinutes)));

        var winner = claims.Where(c => c is not null).Select(c => c!).Should().ContainSingle("UPDLOCK, READPAST hands the requeued job to one runner").Subject;
        winner.Id.Should().Be(job.Id);
        winner.LeaseOwner.Should().NotBe(original!.LeaseOwner!.Value);
    }

    [SqlServerFact]
    public async Task ClaimNextPendingAsync_ConcurrentClaimersOfAStalePreLeaseJob_OnlyOneReclaimsIt()
    {
        // GAP-25: a Running job claimed before GAP-15 (no lease) whose heartbeat is stale is also reclaimed by exactly one runner.
        await QuiesceQueueAsync();
        var job = await AddPendingJobAsync(await _db.SeedTenantAsync());
        await _db.ExecuteAsync(
            """
            UPDATE dbo.crawl_jobs SET status = 1, lease_owner = NULL, lease_until = NULL,
                started_at = DATEADD(HOUR, -1, SYSDATETIMEOFFSET()), heartbeat_at = DATEADD(HOUR, -1, SYSDATETIMEOFFSET())
            WHERE id = @id
            """, ("@id", job.Id));

        var claims = await Task.WhenAll(Enumerable.Range(0, 6)
            .Select(_ => _db.CrawlJobs.ClaimNextPendingAsync(DateTimeOffset.UtcNow, LeaseSeconds, StaleMinutes)));

        var winner = claims.Where(c => c is not null).Select(c => c!).Should().ContainSingle().Subject;
        winner.Id.Should().Be(job.Id);
        winner.LeaseOwner.Should().NotBeNull();
    }

    /// <summary>GAP-11: the page-derived child rows <c>ResetRunAsync</c> deletes before the pages (table.column, lower case).</summary>
    private static readonly string[] ResetDeletesChildren =
    {
        "seo_pagefacts.crawl_page_id", "seo_page_metadata.crawl_page_id", "seo_page_headings.crawl_page_id",
        "seo_page_content_analysis.crawl_page_id", "seo_page_links.crawl_page_id", "seo_page_links.target_crawl_page_id",
        "seo_page_images.crawl_page_id", "seo_structureddata.crawl_page_id", "seo_page_performance_metrics.crawl_page_id"
    };

    /// <summary>GAP-11: user-facing history that only exists for completed jobs; the reset deliberately never deletes it (GAP-15).</summary>
    private static readonly string[] ResetKeepsHistory =
    {
        "seo_page_recommendations.crawl_page_id", "seo_performance_audit_targets.crawl_page_id", "seo_performance_issues.crawl_page_id",
        "seo_performance_recommendations.crawl_page_id", "seo_performance_fix_plans.crawl_page_id",
        "seo_performance_fix_history.crawl_page_id", "seo_performance_comparisons.crawl_page_id"
    };

    [SqlServerFact]
    public async Task ResetRunAsync_EveryCrawlPageForeignKeyIsHandled_AndPagesWithChildRowsAreReset()
    {
        // A new FK to crawl_pages fails this test until ResetRunAsync deletes it (or it is listed as protected history).
        var fks = await _db.ScalarAsync<string>(
            """
            SELECT STRING_AGG(LOWER(CONCAT(OBJECT_NAME(fkc.parent_object_id), N'.', COL_NAME(fkc.parent_object_id, fkc.parent_column_id))), N',')
            FROM sys.foreign_key_columns fkc
            WHERE fkc.referenced_object_id = OBJECT_ID(N'dbo.crawl_pages')
            """);
        fks!.Split(',').Should().BeEquivalentTo(ResetDeletesChildren.Concat(ResetKeepsHistory));

        var t = await _db.SeedTenantAsync();
        var pageId = Guid.NewGuid();
        await _db.ExecuteAsync(
            """
            INSERT INTO dbo.crawl_pages (id, crawl_job_id, url) VALUES (@page, @job, N'https://example.com/');
            INSERT INTO dbo.SEO_PageFacts (crawl_page_id, extraction_version) VALUES (@page, N'1');
            """,
            ("@page", pageId), ("@job", t.CrawlJobId));

        (await _db.CrawlRuns.ResetRunAsync(t.OrganizationId, t.CrawlJobId, null)).Should().BeTrue("the NO ACTION child rows are deleted first");
        (await _db.ScalarAsync<int>("SELECT COUNT(*) FROM dbo.crawl_pages WHERE crawl_job_id = @job", ("@job", t.CrawlJobId))).Should().Be(0);
    }

    [SqlServerFact]
    public async Task GetDetailAsync_JobWithAuditSnapshot_IssuesFoundComesFromTheSnapshot()
    {
        // GAP-11: the job has no seo_findings rows left (a later crawl took them over), but its snapshot recorded 7 issues.
        var t = await _db.SeedTenantAsync();
        await _db.ExecuteAsync("UPDATE dbo.seo_audit_snapshots SET total_issues = 7 WHERE id = @snap", ("@snap", t.SnapshotId));

        var job = await _db.CrawlRuns.GetDetailAsync(t.OrganizationId, t.CrawlJobId);

        job!.IssuesFound.Should().Be(7);
    }

    [SqlServerFact]
    public async Task AddAsync_SecondActiveJobOrRepeatedIdempotencyKey_ThrowsConflict()
    {
        var t = await _db.SeedTenantAsync();
        var active = await AddPendingJobAsync(t, "gap04-key");

        await FluentActions.Awaiting(() => AddPendingJobAsync(t, "gap04-other"))
            .Should().ThrowAsync<ConflictException>("ux_crawl_jobs_active allows one Pending/Running job per website");

        await _db.ExecuteAsync("UPDATE dbo.crawl_jobs SET status = 2 WHERE id = @id", ("@id", active.Id));
        await FluentActions.Awaiting(() => AddPendingJobAsync(t, "gap04-key"))
            .Should().ThrowAsync<ConflictException>("ux_crawl_jobs_idem allows one job per website and idempotency key");
    }
}

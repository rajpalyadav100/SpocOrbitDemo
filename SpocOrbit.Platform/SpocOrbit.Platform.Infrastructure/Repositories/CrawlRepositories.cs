using SpocOrbit.Platform.Application.Models.Crawl;
using SpocOrbit.Platform.Application.Ports.Out;
using SpocOrbit.Platform.Domain.Entities.Crawling;
using SpocOrbit.Platform.Domain.Exceptions;
using SpocOrbit.Platform.Infrastructure.PersistentAdapters.SqlServer;
using Microsoft.Data.SqlClient;

namespace SpocOrbit.Platform.Infrastructure.Repositories;

public sealed class CrawlJobRepository : ICrawlJobRepository
{
    private readonly DapperDataAccess _db;
    public CrawlJobRepository(DapperDataAccess db) => _db = db;

    private const string Cols =
        "id AS Id, website_id AS WebsiteId, organization_id AS OrganizationId, schedule_id AS ScheduleId, " +
        "status AS Status, idempotency_key AS IdempotencyKey, requested_at AS RequestedAt, started_at AS StartedAt, " +
        "completed_at AS CompletedAt, pages_crawled AS PagesCrawled, error AS Error, " +
        // DG-ON-002 run metadata
        "audit_configuration_id AS AuditConfigurationId, pages_discovered AS PagesDiscovered, pages_queued AS PagesQueued, " +
        "pages_skipped AS PagesSkipped, pages_failed AS PagesFailed, cancelled_at AS CancelledAt, " +
        "crawl_source_summary AS CrawlSourceSummary, rule_set_version AS RuleSetVersion, options_json AS OptionsJson, " +
        // DG-CRAWL-XXX run metrics (NULL for historical jobs)
        "urls_found AS UrlsFound, urls_duplicate AS UrlsDuplicate, pages_skipped_limit AS PagesSkippedLimit, " +
        "page_limit AS PageLimit, limit_reached AS LimitReached, stop_reason AS StopReason";

    public async Task AddAsync(CrawlJob job, CancellationToken ct = default)
    {
        try
        {
            await _db.ExecuteAsync(
                """
                INSERT INTO crawl_jobs (id, website_id, organization_id, schedule_id, status, idempotency_key, requested_at,
                                        audit_configuration_id, rule_set_version, crawl_source_summary, options_json)
                VALUES (@Id, @WebsiteId, @OrganizationId, @ScheduleId, @Status, @IdempotencyKey, @RequestedAt,
                        @AuditConfigurationId, @RuleSetVersion, @CrawlSourceSummary, @OptionsJson)
                """,
                new
                {
                    job.Id, job.WebsiteId, job.OrganizationId, job.ScheduleId,
                    Status = (int)job.Status, job.IdempotencyKey, job.RequestedAt,
                    job.AuditConfigurationId, job.RuleSetVersion, job.CrawlSourceSummary, job.OptionsJson
                }, ct);
        }
        catch (SqlException ex) when (ex.Number is 2601 or 2627)
        {
            // A concurrent request won the race on ux_crawl_jobs_active / ux_crawl_jobs_idem (otherwise surfaced as a 500).
            throw new ConflictException("A crawl is already active for this website, or this request was already submitted.");
        }
    }

    public Task<CrawlJobRow?> GetAsync(Guid organizationId, Guid jobId, CancellationToken ct = default) =>
        _db.QuerySingleOrDefaultAsync<CrawlJobRow>(
            $"SELECT {Cols} FROM crawl_jobs WHERE organization_id = @organizationId AND id = @jobId",
            new { organizationId, jobId }, ct);

    public Task<CrawlJobRow?> GetByIdempotencyKeyAsync(Guid websiteId, string idempotencyKey, CancellationToken ct = default) =>
        _db.QuerySingleOrDefaultAsync<CrawlJobRow>(
            $"SELECT {Cols} FROM crawl_jobs WHERE website_id = @websiteId AND idempotency_key = @idempotencyKey",
            new { websiteId, idempotencyKey }, ct);

    public Task<CrawlJobRow?> GetActiveByWebsiteAsync(Guid websiteId, CancellationToken ct = default) =>
        _db.QuerySingleOrDefaultAsync<CrawlJobRow>(
            $"SELECT TOP (1) {Cols} FROM crawl_jobs WHERE website_id = @websiteId AND status IN (0, 1)",
            new { websiteId }, ct);

    public Task<CrawlJobRow?> GetLatestByWebsiteAsync(Guid organizationId, Guid websiteId, CancellationToken ct = default) =>
        _db.QuerySingleOrDefaultAsync<CrawlJobRow>(
            $"""
             SELECT TOP (1) {Cols} FROM crawl_jobs
             WHERE organization_id = @organizationId AND website_id = @websiteId
             ORDER BY requested_at DESC
             """,
            new { organizationId, websiteId }, ct);

    public Task<CrawlJobRow?> GetLatestCompletedByWebsiteAsync(Guid organizationId, Guid websiteId, CancellationToken ct = default) =>
        _db.QuerySingleOrDefaultAsync<CrawlJobRow>(
            $"""
             SELECT TOP (1) {Cols} FROM crawl_jobs
             WHERE organization_id = @organizationId AND website_id = @websiteId AND status = 2
             ORDER BY completed_at DESC, requested_at DESC
             """,
            new { organizationId, websiteId }, ct);

    public Task<IReadOnlyList<CrawlJobRow>> ListByWebsiteAsync(Guid organizationId, Guid websiteId, int limit, CancellationToken ct = default) =>
        _db.QueryAsync<CrawlJobRow>(
            $"""
             SELECT TOP (@limit) {Cols} FROM crawl_jobs
             WHERE organization_id = @organizationId AND website_id = @websiteId
             ORDER BY requested_at DESC
             """,
            new { organizationId, websiteId, limit }, ct);

    public Task<CrawlJobRow?> ClaimNextPendingAsync(DateTimeOffset startedAt, int leaseSeconds, int staleMinutes, CancellationToken ct = default) =>
        // Atomically take one claimable job and mark it Running under a new lease. UPDLOCK + READPAST lets multiple workers
        // pull distinct jobs without blocking each other (the T-SQL equivalent of SKIP LOCKED).
        // GAP-15: a Running job is claimable only once its lease expired (same pattern as crawl_post_runs); a job claimed before
        // GAP-15 has no lease and expires staleMinutes after its last heartbeat. Lease math uses database time (no clock skew).
        _db.QuerySingleOrDefaultAsync<CrawlJobRow>(
            """
            WITH next_job AS (
                SELECT TOP (1) *
                FROM crawl_jobs WITH (UPDLOCK, READPAST, ROWLOCK)
                WHERE status = 0
                   OR (status = 1
                       AND COALESCE(lease_until, DATEADD(MINUTE, @staleMinutes, COALESCE(heartbeat_at, started_at, requested_at)))
                           < SYSDATETIMEOFFSET())
                ORDER BY requested_at
            )
            UPDATE next_job
            SET started_at = COALESCE(CASE WHEN status = 1 THEN started_at END, @startedAt),
                status = 1, heartbeat_at = @startedAt,
                lease_owner = NEWID(), lease_until = DATEADD(SECOND, @leaseSeconds, SYSDATETIMEOFFSET()),
                updated_at = SYSDATETIMEOFFSET()
            OUTPUT inserted.id AS Id, inserted.website_id AS WebsiteId, inserted.organization_id AS OrganizationId,
                   inserted.schedule_id AS ScheduleId, inserted.status AS Status, inserted.idempotency_key AS IdempotencyKey,
                   inserted.requested_at AS RequestedAt, inserted.started_at AS StartedAt,
                   inserted.completed_at AS CompletedAt, inserted.pages_crawled AS PagesCrawled, inserted.error AS Error,
                   inserted.audit_configuration_id AS AuditConfigurationId, inserted.pages_discovered AS PagesDiscovered,
                   inserted.pages_queued AS PagesQueued, inserted.pages_skipped AS PagesSkipped, inserted.pages_failed AS PagesFailed,
                   inserted.cancelled_at AS CancelledAt, inserted.crawl_source_summary AS CrawlSourceSummary,
                   inserted.rule_set_version AS RuleSetVersion, inserted.options_json AS OptionsJson,
                   inserted.urls_found AS UrlsFound, inserted.urls_duplicate AS UrlsDuplicate,
                   inserted.pages_skipped_limit AS PagesSkippedLimit, inserted.page_limit AS PageLimit,
                   inserted.limit_reached AS LimitReached, inserted.stop_reason AS StopReason,
                   inserted.lease_owner AS LeaseOwner;
            """,
            new { startedAt, leaseSeconds, staleMinutes }, ct);

    public Task SetPagesCrawledAsync(Guid jobId, int pagesCrawled, Guid? leaseOwner, CancellationToken ct = default) =>
        // GAP-15: a runner only writes a job it still owns.
        _db.ExecuteAsync(
            """
            UPDATE crawl_jobs SET pages_crawled = @pagesCrawled, updated_at = SYSDATETIMEOFFSET()
            WHERE id = @jobId AND (@leaseOwner IS NULL OR lease_owner = @leaseOwner)
            """,
            new { jobId, pagesCrawled, leaseOwner }, ct);

    public async Task<int> TransitionStatusAsync(Guid jobId, int expectedFrom, int to, DateTimeOffset? startedAt, DateTimeOffset? completedAt, string? error,
        Guid? leaseOwner, CancellationToken ct = default) =>
        await _db.ExecuteAsync(
            """
            UPDATE crawl_jobs
            SET status = @to,
                started_at = COALESCE(@startedAt, started_at),
                completed_at = COALESCE(@completedAt, completed_at),
                error = COALESCE(@error, error),
                cancelled_at = CASE WHEN @to = 4 THEN SYSDATETIMEOFFSET() ELSE cancelled_at END,
                updated_at = SYSDATETIMEOFFSET()
            WHERE id = @jobId AND status = @expectedFrom
              AND (@leaseOwner IS NULL OR lease_owner = @leaseOwner) -- GAP-15: a runner only finishes a job it still owns
            """,
            new { jobId, expectedFrom, to, startedAt, completedAt, error, leaseOwner }, ct);
}

public sealed class CrawlScheduleRepository : ICrawlScheduleRepository
{
    private readonly DapperDataAccess _db;
    public CrawlScheduleRepository(DapperDataAccess db) => _db = db;

    // DG-ON-013 F2: the scheduler also needs the timezone / time-of-day / page scope / failure count.
    private const string ScheduleColumns =
        """
        id AS Id, website_id AS WebsiteId, organization_id AS OrganizationId, frequency AS Frequency,
        enabled AS Enabled, next_run_at AS NextRunAt, last_run_at AS LastRunAt,
        timezone AS Timezone, day_of_week AS DayOfWeek, day_of_month AS DayOfMonth, time_of_day AS TimeOfDay, page_scope AS PageScope,
        selected_pages_json AS SelectedPagesJson, consecutive_failures AS ConsecutiveFailures
        """;

    public Task<CrawlScheduleRow?> GetByWebsiteAsync(Guid websiteId, CancellationToken ct = default) =>
        _db.QuerySingleOrDefaultAsync<CrawlScheduleRow>(
            $"SELECT {ScheduleColumns} FROM crawl_schedules WHERE website_id = @websiteId",
            new { websiteId }, ct);

    public Task<IReadOnlyList<CrawlScheduleRow>> ListDueAsync(DateTimeOffset now, int limit, CancellationToken ct = default) =>
        _db.QueryAsync<CrawlScheduleRow>(
            $"""
            SELECT {ScheduleColumns}
            FROM crawl_schedules
            WHERE enabled = 1 AND status = N'Active' AND frequency <> 0 AND next_run_at IS NOT NULL AND next_run_at <= @now
            ORDER BY next_run_at
            OFFSET 0 ROWS FETCH NEXT @limit ROWS ONLY
            """,
            new { now, limit }, ct);

    public async Task<int> TryClaimDueAsync(Guid scheduleId, DateTimeOffset observedNextRun, DateTimeOffset newNextRun, DateTimeOffset lastRun, CancellationToken ct = default) =>
        await _db.ExecuteAsync(
            """
            UPDATE crawl_schedules
            SET next_run_at = @newNextRun, last_run_at = @lastRun, updated_at = SYSDATETIMEOFFSET()
            WHERE id = @scheduleId AND next_run_at = @observedNextRun
            """,
            new { scheduleId, observedNextRun, newNextRun, lastRun }, ct);

    /// <remarks>Deprecated (GAP-09): no longer called; schedules are written by CrawlSettingsRepository.SaveAsync.</remarks>
    public Task UpsertAsync(CrawlSchedule s, CancellationToken ct = default) =>
        _db.ExecuteAsync(
            """
            MERGE crawl_schedules WITH (HOLDLOCK) AS t
            USING (SELECT @WebsiteId AS website_id) AS s
                ON t.website_id = s.website_id
            WHEN MATCHED THEN
                UPDATE SET frequency = @Frequency,
                    enabled = @Enabled,
                    status = CASE WHEN @Enabled = 1 THEN N'Active' ELSE N'Disabled' END,
                    next_run_at = @NextRunAt,
                    updated_at = SYSDATETIMEOFFSET()
            WHEN NOT MATCHED THEN
                INSERT (id, website_id, organization_id, frequency, enabled, next_run_at, last_run_at)
                VALUES (@Id, @WebsiteId, @OrganizationId, @Frequency, @Enabled, @NextRunAt, @LastRunAt);
            """,
            new
            {
                s.Id, s.WebsiteId, s.OrganizationId, Frequency = (int)s.Frequency,
                s.Enabled, s.NextRunAt, s.LastRunAt
            }, ct);
}

public sealed class CrawlPageRepository : ICrawlPageRepository
{
    private readonly DapperDataAccess _db;
    public CrawlPageRepository(DapperDataAccess db) => _db = db;

    public async Task<bool> AddAsync(CrawlPage p, Guid? leaseOwner, CancellationToken ct = default)
    {
        try
        {
            // GAP-15: the row is only written while the runner still owns the job, so a runner whose lease was reclaimed cannot
            // add pages after the new owner reset the job.
            var inserted = await _db.ExecuteAsync(
                """
                INSERT INTO crawl_pages (id, crawl_job_id, url, status, status_code, title, content_hash, depth, error, fetched_at,
                                         discovery_source, final_url, redirect_chain_json, content_type, response_bytes,
                                         discovered_at, queued_at, completed_at, skipped_reason, url_key)
                SELECT @Id, @CrawlJobId, @Url, @Status, @StatusCode, @Title, @ContentHash, @Depth, @Error, @FetchedAt,
                       @DiscoverySource, @FinalUrl, @RedirectChainJson, @ContentType, @ResponseBytes,
                       @DiscoveredAt, @QueuedAt, @CompletedAt, @SkippedReason, @UrlKey
                WHERE @LeaseOwner IS NULL
                   OR EXISTS (SELECT 1 FROM crawl_jobs WHERE id = @CrawlJobId AND lease_owner = @LeaseOwner)
                """,
                new
                {
                    p.Id, p.CrawlJobId, p.Url, Status = (int)p.Status, p.StatusCode,
                    p.Title, p.ContentHash, p.Depth, p.Error, p.FetchedAt,
                    p.DiscoverySource, p.FinalUrl, p.RedirectChainJson, p.ContentType, p.ResponseBytes,
                    p.DiscoveredAt, p.QueuedAt, p.CompletedAt, p.SkippedReason, p.UrlKey, LeaseOwner = leaseOwner
                }, ct);
            return inserted == 1;
        }
        catch (SqlException ex) when (ex.Number is 2601 or 2627)
        {
            // DG-CRAWL-XXX: ux_crawl_pages_job_urlkey — this job already has a row for the same page (e.g. a recovered run).
            return false;
        }
    }

    public async Task<int> CountByJobAsync(Guid crawlJobId, CancellationToken ct = default) =>
        await _db.QuerySingleOrDefaultAsync<int>(
            "SELECT COUNT(*) FROM crawl_pages WHERE crawl_job_id = @crawlJobId",
            new { crawlJobId }, ct);
}

/// <summary>DG-ON-002: configuration persistence. Every query filters organization_id (no global filter).</summary>
public sealed class CrawlConfigurationRepository : ICrawlConfigurationRepository
{
    private readonly DapperDataAccess _db;
    public CrawlConfigurationRepository(DapperDataAccess db) => _db = db;

    private const string Cols =
        "id AS Id, organization_id AS OrganizationId, website_id AS WebsiteId, name AS Name, max_pages AS MaxPages, " +
        "max_depth AS MaxDepth, time_limit_seconds AS TimeLimitSeconds, max_page_size_bytes AS MaxPageSizeBytes, " +
        "max_concurrency AS MaxConcurrency, requests_per_host_second AS RequestsPerHostSecond, " +
        "discover_homepage AS DiscoverHomepage, discover_sitemap AS DiscoverSitemap, discover_seed_urls AS DiscoverSeedUrls, " +
        "seed_urls_json AS SeedUrlsJson, allowed_domains_json AS AllowedDomainsJson, respect_robots_txt AS RespectRobotsTxt, " +
        "follow_redirects AS FollowRedirects, rule_set_version AS RuleSetVersion, post_crawl_modules_json AS PostCrawlModulesJson, " +
        // DG-ON-017: crawl settings columns (V086)
        "crawl_source_mode AS CrawlSourceMode, sitemap_url AS SitemapUrl, include_patterns_json AS IncludePatternsJson, " +
        "exclude_patterns_json AS ExcludePatternsJson, skip_unchanged_pages AS SkipUnchangedPages, " +
        "retry_failed_pages AS RetryFailedPages, CAST(max_page_retries AS INT) AS MaxPageRetries, updated_by AS UpdatedBy";

    public Task<CrawlConfigurationRow?> GetByWebsiteAsync(Guid organizationId, Guid websiteId, CancellationToken ct = default) =>
        _db.QuerySingleOrDefaultAsync<CrawlConfigurationRow>(
            $"SELECT {Cols} FROM seo_audit_configurations WHERE organization_id = @organizationId AND website_id = @websiteId AND is_active = 1",
            new { organizationId, websiteId }, ct);

    public Task<CrawlConfigurationRow?> GetAsync(Guid organizationId, Guid configurationId, CancellationToken ct = default) =>
        _db.QuerySingleOrDefaultAsync<CrawlConfigurationRow>(
            $"SELECT {Cols} FROM seo_audit_configurations WHERE organization_id = @organizationId AND id = @configurationId AND is_active = 1",
            new { organizationId, configurationId }, ct);

    public Task UpsertAsync(CrawlConfiguration c, CancellationToken ct = default) =>
        _db.ExecuteAsync(
            """
            MERGE seo_audit_configurations WITH (HOLDLOCK) AS t
            USING (SELECT @WebsiteId AS website_id, @OrganizationId AS organization_id) AS s
                ON t.website_id = s.website_id AND t.organization_id = s.organization_id
            WHEN MATCHED THEN
                UPDATE SET name = @Name, max_pages = @MaxPages, max_depth = @MaxDepth, time_limit_seconds = @TimeLimitSeconds,
                    max_page_size_bytes = @MaxPageSizeBytes, max_concurrency = @MaxConcurrency,
                    requests_per_host_second = @RequestsPerHostSecond, discover_homepage = @DiscoverHomepage,
                    discover_sitemap = @DiscoverSitemap, discover_seed_urls = @DiscoverSeedUrls,
                    seed_urls_json = @SeedUrlsJson, allowed_domains_json = @AllowedDomainsJson,
                    respect_robots_txt = @RespectRobotsTxt, follow_redirects = @FollowRedirects,
                    rule_set_version = @RuleSetVersion, post_crawl_modules_json = @PostCrawlModulesJson,
                    is_active = 1, updated_at = SYSDATETIMEOFFSET()
            WHEN NOT MATCHED THEN
                INSERT (id, organization_id, website_id, name, max_pages, max_depth, time_limit_seconds, max_page_size_bytes,
                        max_concurrency, requests_per_host_second, discover_homepage, discover_sitemap, discover_seed_urls,
                        seed_urls_json, allowed_domains_json, respect_robots_txt, follow_redirects, rule_set_version,
                        post_crawl_modules_json, is_default, is_active, created_by)
                VALUES (@Id, @OrganizationId, @WebsiteId, @Name, @MaxPages, @MaxDepth, @TimeLimitSeconds, @MaxPageSizeBytes,
                        @MaxConcurrency, @RequestsPerHostSecond, @DiscoverHomepage, @DiscoverSitemap, @DiscoverSeedUrls,
                        @SeedUrlsJson, @AllowedDomainsJson, @RespectRobotsTxt, @FollowRedirects, @RuleSetVersion,
                        @PostCrawlModulesJson, 1, 1, @CreatedBy);
            """,
            new
            {
                c.Id, c.OrganizationId, c.WebsiteId, c.Name, c.MaxPages, c.MaxDepth, c.TimeLimitSeconds, c.MaxPageSizeBytes,
                c.MaxConcurrency, c.RequestsPerHostSecond, c.DiscoverHomepage, c.DiscoverSitemap, c.DiscoverSeedUrls,
                c.SeedUrlsJson, c.AllowedDomainsJson, c.RespectRobotsTxt, c.FollowRedirects, c.RuleSetVersion,
                c.PostCrawlModulesJson, c.CreatedBy
            }, ct);
}

/// <summary>DG-ON-002: run progress, cancellation polling, history and stale-job recovery. Tenant-filtered via crawl_jobs.organization_id.</summary>
public sealed class CrawlRunRepository : ICrawlRunRepository
{
    private readonly DapperDataAccess _db;
    public CrawlRunRepository(DapperDataAccess db) => _db = db;

    private const string JobCols =
        "j.id AS Id, j.website_id AS WebsiteId, j.organization_id AS OrganizationId, j.schedule_id AS ScheduleId, " +
        "j.status AS Status, j.idempotency_key AS IdempotencyKey, j.requested_at AS RequestedAt, j.started_at AS StartedAt, " +
        "j.completed_at AS CompletedAt, j.pages_crawled AS PagesCrawled, j.error AS Error, " +
        "j.audit_configuration_id AS AuditConfigurationId, j.pages_discovered AS PagesDiscovered, j.pages_queued AS PagesQueued, " +
        "j.pages_skipped AS PagesSkipped, j.pages_failed AS PagesFailed, j.cancelled_at AS CancelledAt, " +
        "j.crawl_source_summary AS CrawlSourceSummary, j.rule_set_version AS RuleSetVersion, j.options_json AS OptionsJson, " +
        "j.urls_found AS UrlsFound, j.urls_duplicate AS UrlsDuplicate, j.pages_skipped_limit AS PagesSkippedLimit, " +
        "j.page_limit AS PageLimit, j.limit_reached AS LimitReached, j.stop_reason AS StopReason, " +
        // GAP-11: a job's issue count is the one frozen in its audit snapshot (one per job). seo_findings.crawl_job_id only holds the
        // latest crawl that touched a finding, so the live count is the fallback for a job without a snapshot (running, or retention-pruned).
        "COALESCE((SELECT s.total_issues FROM seo_audit_snapshots s WHERE s.crawl_job_id = j.id AND s.organization_id = j.organization_id), " +
        "(SELECT COUNT(*) FROM seo_findings f WHERE f.crawl_job_id = j.id AND f.organization_id = j.organization_id)) AS IssuesFound";

    public Task<int?> GetStatusAsync(Guid organizationId, Guid jobId, CancellationToken ct = default) =>
        _db.QuerySingleOrDefaultAsync<int?>(
            "SELECT status FROM crawl_jobs WHERE organization_id = @organizationId AND id = @jobId",
            new { organizationId, jobId }, ct);

    public async Task<bool> ResetRunAsync(Guid organizationId, Guid jobId, Guid? leaseOwner, CancellationToken ct = default) =>
        // GAP-15: one transaction, owner-guarded. The job row is updated first, so its lock is held until COMMIT: no other runner
        // can claim (READPAST) or write (owner guard) the job meanwhile. The pages' crawl-time and page-derived child rows are
        // deleted before the pages so the NO ACTION foreign keys never block the reset. Tables holding user-facing history
        // (recommendations, performance audits and fix plans, CMS changes) are deliberately not touched: they are only created for
        // completed jobs; if one exists, the FK error rolls the whole reset back and the job fails instead of losing that history.
        await _db.QuerySingleOrDefaultAsync<int>(
            """
            SET NOCOUNT ON;
            SET XACT_ABORT ON;
            BEGIN TRAN;

            UPDATE crawl_jobs
            SET pages_discovered = 0, pages_queued = 0, pages_skipped = 0, pages_failed = 0, pages_crawled = 0,
                urls_found = 0, urls_duplicate = 0, pages_skipped_limit = 0, limit_reached = 0, stop_reason = NULL,
                heartbeat_at = SYSDATETIMEOFFSET(), updated_at = SYSDATETIMEOFFSET()
            WHERE id = @jobId AND organization_id = @organizationId
              AND (@leaseOwner IS NULL OR lease_owner = @leaseOwner);
            DECLARE @owned INT = @@ROWCOUNT;

            IF @owned = 1
            BEGIN
                DELETE c FROM SEO_PageFacts c INNER JOIN crawl_pages p ON p.id = c.crawl_page_id WHERE p.crawl_job_id = @jobId;
                DELETE c FROM seo_page_metadata c INNER JOIN crawl_pages p ON p.id = c.crawl_page_id WHERE p.crawl_job_id = @jobId;
                DELETE c FROM seo_page_headings c INNER JOIN crawl_pages p ON p.id = c.crawl_page_id WHERE p.crawl_job_id = @jobId;
                DELETE c FROM seo_page_content_analysis c INNER JOIN crawl_pages p ON p.id = c.crawl_page_id WHERE p.crawl_job_id = @jobId;
                DELETE c FROM seo_page_links c
                WHERE EXISTS (SELECT 1 FROM crawl_pages p WHERE p.crawl_job_id = @jobId AND (p.id = c.crawl_page_id OR p.id = c.target_crawl_page_id));
                DELETE c FROM seo_page_images c INNER JOIN crawl_pages p ON p.id = c.crawl_page_id WHERE p.crawl_job_id = @jobId;
                DELETE c FROM SEO_StructuredData c INNER JOIN crawl_pages p ON p.id = c.crawl_page_id WHERE p.crawl_job_id = @jobId;
                DELETE c FROM seo_page_performance_metrics c INNER JOIN crawl_pages p ON p.id = c.crawl_page_id WHERE p.crawl_job_id = @jobId;

                DELETE FROM crawl_pages WHERE crawl_job_id = @jobId;
            END

            COMMIT;
            SELECT @owned;
            """,
            new { organizationId, jobId, leaseOwner }, ct) == 1;

    public Task SaveRunMetricsAsync(Guid organizationId, Guid jobId, Guid? leaseOwner, CrawlRunMetrics m, CancellationToken ct = default) =>
        _db.ExecuteAsync(
            """
            UPDATE crawl_jobs
            SET urls_found = @UrlsFound, urls_duplicate = @Duplicates, pages_skipped_limit = @SkippedByLimit,
                page_limit = @PageLimit, limit_reached = @LimitReached, stop_reason = @StopReason,
                updated_at = SYSDATETIMEOFFSET()
            WHERE id = @jobId AND organization_id = @organizationId
              AND (@leaseOwner IS NULL OR lease_owner = @leaseOwner)
            """,
            new { organizationId, jobId, leaseOwner, m.UrlsFound, m.Duplicates, m.SkippedByLimit, m.PageLimit, m.LimitReached, m.StopReason }, ct);

    public async Task<bool> UpdateProgressAsync(Guid organizationId, Guid jobId, Guid? leaseOwner, int leaseSeconds,
        int discovered, int queued, int crawled, int skipped, int failed, DateTimeOffset now, CancellationToken ct = default) =>
        // GAP-15: the heartbeat is the lease renewal. Guarded by owner only (not status), so a user cancellation is still
        // noticed through the status poll rather than reported as a lost lease.
        await _db.ExecuteAsync(
            """
            UPDATE crawl_jobs
            SET pages_discovered = @discovered, pages_queued = @queued, pages_crawled = @crawled,
                pages_skipped = @skipped, pages_failed = @failed, heartbeat_at = @now,
                lease_until = CASE WHEN @leaseOwner IS NULL THEN lease_until ELSE DATEADD(SECOND, @leaseSeconds, SYSDATETIMEOFFSET()) END,
                updated_at = SYSDATETIMEOFFSET()
            WHERE id = @jobId AND organization_id = @organizationId
              AND (@leaseOwner IS NULL OR lease_owner = @leaseOwner)
            """,
            new { organizationId, jobId, leaseOwner, leaseSeconds, discovered, queued, crawled, skipped, failed, now }, ct) == 1;

    public Task<CrawlJobRow?> GetDetailAsync(Guid organizationId, Guid jobId, CancellationToken ct = default) =>
        _db.QuerySingleOrDefaultAsync<CrawlJobRow>(
            $"SELECT {JobCols} FROM crawl_jobs j WHERE j.organization_id = @organizationId AND j.id = @jobId",
            new { organizationId, jobId }, ct);

    public async Task<(IReadOnlyList<CrawlJobRow> Items, long TotalCount)> ListPagedAsync(
        Guid organizationId, Guid websiteId, int page, int pageSize, CancellationToken ct = default)
    {
        var total = await _db.QuerySingleOrDefaultAsync<long>(
            "SELECT COUNT_BIG(*) FROM crawl_jobs WHERE organization_id = @organizationId AND website_id = @websiteId",
            new { organizationId, websiteId }, ct);

        var items = await _db.QueryAsync<CrawlJobRow>(
            $"""
             SELECT {JobCols}, seq.n AS AuditSequence FROM crawl_jobs j
             -- Design gap 2: position among the website's jobs requested on the same UTC day (oldest = 1), for the readable audit number.
             CROSS APPLY (SELECT COUNT(*) AS n FROM crawl_jobs k
                          WHERE k.organization_id = j.organization_id AND k.website_id = j.website_id
                            AND k.requested_at >= CAST(CAST(SWITCHOFFSET(j.requested_at, '+00:00') AS date) AS datetimeoffset(7))
                            AND (k.requested_at < j.requested_at OR (k.requested_at = j.requested_at AND k.id <= j.id))) seq
             WHERE j.organization_id = @organizationId AND j.website_id = @websiteId
             ORDER BY j.requested_at DESC, j.id
             OFFSET @offset ROWS FETCH NEXT @pageSize ROWS ONLY
             """,
            new { organizationId, websiteId, offset = (page - 1) * pageSize, pageSize }, ct);
        return (items, total);
    }

    public async Task<int> RequeueStaleRunningAsync(DateTimeOffset staleBefore, CancellationToken ct = default) =>
        // Atomic: a job another worker is still heartbeating is never touched; two recovering workers cannot both win.
        await _db.ExecuteAsync(
            """
            UPDATE crawl_jobs
            SET status = 0, started_at = NULL, updated_at = SYSDATETIMEOFFSET()
            WHERE status = 1 AND COALESCE(heartbeat_at, started_at, requested_at) < @staleBefore
            """,
            new { staleBefore }, ct);
}

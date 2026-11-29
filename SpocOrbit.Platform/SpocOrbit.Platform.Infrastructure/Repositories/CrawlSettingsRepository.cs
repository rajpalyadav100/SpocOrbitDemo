using SpocOrbit.Platform.Application.Models.Crawl;
using SpocOrbit.Platform.Application.Ports.Out;
using SpocOrbit.Platform.Infrastructure.PersistentAdapters.SqlServer;

namespace SpocOrbit.Platform.Infrastructure.Repositories;

/// <summary>
/// DG-ON-017: On-Page SEO Settings persistence over the existing seo_audit_configurations / crawl_schedules / crawl_pages tables and the
/// append-only crawl_settings_events. No unit of work exists, so the save is one T-SQL batch inside a transaction (XACT_ABORT).
/// Every statement filters organization_id.
/// </summary>
public sealed class CrawlSettingsRepository : ICrawlSettingsRepository
{
    private readonly DapperDataAccess _db;
    public CrawlSettingsRepository(DapperDataAccess db) => _db = db;

    public Task SaveAsync(CrawlSettingsSave s, CancellationToken ct = default) =>
        _db.ExecuteAsync(
            """
            SET XACT_ABORT ON;
            BEGIN TRY
                BEGIN TRAN;

                -- Configuration: only the settings columns change on update, so values saved through crawl/configurations
                -- (time limit, concurrency, seed URLs, allowed domains, ...) are kept. robots.txt is always respected.
                MERGE seo_audit_configurations WITH (HOLDLOCK) AS t
                USING (SELECT @WebsiteId AS website_id, @OrganizationId AS organization_id) AS src
                    ON t.website_id = src.website_id AND t.organization_id = src.organization_id
                WHEN MATCHED THEN
                    UPDATE SET max_pages = @MaxPages, max_depth = @MaxDepth, discover_homepage = @DiscoverHomepage,
                        discover_sitemap = @DiscoverSitemap, respect_robots_txt = 1, post_crawl_modules_json = @PostCrawlModulesJson,
                        crawl_source_mode = @CrawlSourceMode, sitemap_url = @SitemapUrl,
                        include_patterns_json = @IncludePatternsJson, exclude_patterns_json = @ExcludePatternsJson,
                        skip_unchanged_pages = @SkipUnchangedPages, retry_failed_pages = @RetryFailedPages,
                        max_page_retries = @MaxPageRetries, updated_by = @ActorUserId,
                        is_active = 1, updated_at = SYSDATETIMEOFFSET()
                WHEN NOT MATCHED THEN
                    INSERT (id, organization_id, website_id, name, max_pages, max_depth, time_limit_seconds, max_page_size_bytes,
                            max_concurrency, requests_per_host_second, discover_homepage, discover_sitemap, discover_seed_urls,
                            seed_urls_json, allowed_domains_json, respect_robots_txt, follow_redirects, rule_set_version,
                            post_crawl_modules_json, crawl_source_mode, sitemap_url, include_patterns_json, exclude_patterns_json,
                            skip_unchanged_pages, retry_failed_pages, max_page_retries, is_default, is_active, created_by, updated_by)
                    VALUES (@ConfigurationId, @OrganizationId, @WebsiteId, N'Default website crawl', @MaxPages, @MaxDepth,
                            @TimeLimitSeconds, @MaxPageSizeBytes, @MaxConcurrency, @RequestsPerHostSecond, @DiscoverHomepage,
                            @DiscoverSitemap, 1, N'[]', N'[]', 1, 1, @RuleSetVersion,
                            @PostCrawlModulesJson, @CrawlSourceMode, @SitemapUrl, @IncludePatternsJson, @ExcludePatternsJson,
                            @SkipUnchangedPages, @RetryFailedPages, @MaxPageRetries, 1, 1, @ActorUserId, @ActorUserId);

                -- Schedule: the website's single crawl_schedules row (existing scheduler contract). Page scope is untouched.
                IF @HasSchedule = 1
                    MERGE crawl_schedules WITH (HOLDLOCK) AS t
                    USING (SELECT @WebsiteId AS website_id) AS src
                        ON t.website_id = src.website_id
                    WHEN MATCHED AND t.organization_id = @OrganizationId THEN
                        UPDATE SET frequency = @Frequency, enabled = @Enabled,
                            status = CASE WHEN @Enabled = 1 THEN N'Active' ELSE N'Disabled' END,
                            timezone = @Timezone, day_of_week = @DayOfWeek, day_of_month = @DayOfMonth, time_of_day = @TimeOfDay, next_run_at = @NextRunAt,
                            consecutive_failures = CASE WHEN @Enabled = 1 THEN 0 ELSE consecutive_failures END,
                            updated_at = SYSDATETIMEOFFSET()
                    WHEN NOT MATCHED THEN
                        INSERT (id, website_id, organization_id, frequency, enabled, status, timezone, day_of_week, day_of_month, time_of_day,
                                page_scope, next_run_at, created_by)
                        VALUES (@ScheduleId, @WebsiteId, @OrganizationId, @Frequency, @Enabled,
                                CASE WHEN @Enabled = 1 THEN N'Active' ELSE N'Disabled' END, @Timezone, @DayOfWeek, @DayOfMonth, @TimeOfDay,
                                N'All', @NextRunAt, @ActorUserId);

                INSERT INTO crawl_settings_events (organization_id, website_id, event_type, previous_json, new_json, actor_user_id)
                VALUES (@OrganizationId, @WebsiteId, N'SettingsUpdated', @PreviousJson, @NewJson, @ActorUserId);

                IF @ScheduleEventType IS NOT NULL
                    INSERT INTO crawl_settings_events (organization_id, website_id, event_type, actor_user_id)
                    VALUES (@OrganizationId, @WebsiteId, @ScheduleEventType, @ActorUserId);

                COMMIT;
            END TRY
            BEGIN CATCH
                IF @@TRANCOUNT > 0 ROLLBACK;
                THROW;
            END CATCH
            """,
            new
            {
                s.OrganizationId, s.WebsiteId, s.ConfigurationId, s.ActorUserId, s.RuleSetVersion, s.MaxPages, s.MaxDepth,
                s.Defaults.TimeLimitSeconds, s.Defaults.MaxPageSizeBytes, s.Defaults.MaxConcurrency, s.Defaults.RequestsPerHostSecond,
                s.DiscoverHomepage, s.DiscoverSitemap, s.CrawlSourceMode, s.SitemapUrl, s.IncludePatternsJson, s.ExcludePatternsJson,
                s.PostCrawlModulesJson, s.SkipUnchangedPages, s.RetryFailedPages, MaxPageRetries = (byte)s.MaxPageRetries,
                HasSchedule = s.Schedule is not null,
                ScheduleId = s.Schedule?.ScheduleId ?? Guid.Empty,
                Frequency = s.Schedule?.Frequency ?? 0,
                Enabled = s.Schedule?.Enabled ?? false,
                Timezone = s.Schedule?.Timezone,
                DayOfWeek = s.Schedule?.DayOfWeek,
                DayOfMonth = s.Schedule?.DayOfMonth, // GAP-30
                TimeOfDay = s.Schedule?.TimeOfDay,
                NextRunAt = s.Schedule?.NextRunAt,
                s.PreviousJson, s.NewJson, s.ScheduleEventType
            }, ct);

    public Task AddEventAsync(Guid organizationId, Guid websiteId, string eventType, Guid? crawlJobId, Guid? actorUserId, string? newJson,
        CancellationToken ct = default) =>
        _db.ExecuteAsync(
            """
            INSERT INTO crawl_settings_events (organization_id, website_id, event_type, new_json, crawl_job_id, actor_user_id)
            VALUES (@organizationId, @websiteId, @eventType, @newJson, @crawlJobId, @actorUserId)
            """,
            new { organizationId, websiteId, eventType, newJson, crawlJobId, actorUserId }, ct);

    public Task<IReadOnlyList<string>> ListPreviousCrawlUrlsAsync(Guid organizationId, Guid websiteId, Guid excludeJobId, int limit,
        CancellationToken ct = default) =>
        _db.QueryAsync<string>(
            """
            DECLARE @jobId UNIQUEIDENTIFIER =
                (SELECT TOP (1) id FROM crawl_jobs
                 WHERE organization_id = @organizationId AND website_id = @websiteId AND status = 2 AND id <> @excludeJobId
                 ORDER BY completed_at DESC, id);

            SELECT TOP (@limit) p.url
            FROM crawl_pages p
            INNER JOIN crawl_jobs j ON j.id = p.crawl_job_id AND j.organization_id = @organizationId
            WHERE p.crawl_job_id = @jobId AND p.status = 1
            ORDER BY p.depth, p.url
            """,
            new { organizationId, websiteId, excludeJobId, limit }, ct);

    public Task<IReadOnlyList<Guid>> ListChangedPageIdsAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, int limit,
        CancellationToken ct = default) =>
        _db.QueryAsync<Guid>(
            """
            DECLARE @previousJobId UNIQUEIDENTIFIER =
                (SELECT TOP (1) id FROM crawl_jobs
                 WHERE organization_id = @organizationId AND website_id = @websiteId AND status = 2 AND id <> @crawlJobId
                   AND completed_at < (SELECT requested_at FROM crawl_jobs WHERE id = @crawlJobId AND organization_id = @organizationId)
                 ORDER BY completed_at DESC, id);

            SELECT TOP (@limit) p.id
            FROM crawl_pages p
            INNER JOIN crawl_jobs j ON j.id = p.crawl_job_id AND j.organization_id = @organizationId AND j.website_id = @websiteId
            WHERE p.crawl_job_id = @crawlJobId AND p.status = 1 AND p.content_hash IS NOT NULL -- fetched HTML pages only
              AND NOT EXISTS (
                  SELECT 1 FROM crawl_pages prev
                  WHERE prev.crawl_job_id = @previousJobId AND prev.url_key = p.url_key
                    AND prev.content_hash IS NOT NULL AND prev.content_hash = p.content_hash)
            ORDER BY p.depth, p.id
            """,
            new { organizationId, websiteId, crawlJobId, limit }, ct);
}

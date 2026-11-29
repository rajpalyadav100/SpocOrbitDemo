using Microsoft.Data.SqlClient;
using SpocOrbit.Platform.Application.Models.Crawl;
using SpocOrbit.Platform.Application.Ports.Out;
using SpocOrbit.Platform.Infrastructure.PersistentAdapters.SqlServer;

namespace SpocOrbit.Platform.Infrastructure.Repositories;

/// <summary>DG-ON-XXX: crawl_post_runs persistence. Claims are atomic (UPDLOCK, READPAST + lease); module counts filter organization_id.</summary>
public sealed class PostCrawlRunRepository : IPostCrawlRunRepository
{
    private readonly DapperDataAccess _db;
    public PostCrawlRunRepository(DapperDataAccess db) => _db = db;

    public async Task<bool> TryCreateAsync(PostCrawlRunRow run, CancellationToken ct = default)
    {
        try
        {
            await _db.ExecuteAsync(
                """
                INSERT INTO crawl_post_runs (id, organization_id, website_id, crawl_job_id, modules_json, stage, status, next_attempt_at, created_at, updated_at)
                VALUES (@Id, @OrganizationId, @WebsiteId, @CrawlJobId, @ModulesJson, @Stage, @Status, @NextAttemptAt, @CreatedAt, @CreatedAt)
                """, run, ct);
            return true;
        }
        catch (SqlException ex) when (ex.Number is 2601 or 2627)
        {
            return false; // ux_crawl_post_runs_job: this crawl job already has its post-crawl run
        }
    }

    public Task<PostCrawlRunRow?> ClaimNextDueAsync(DateTimeOffset now, DateTimeOffset leaseUntil, CancellationToken ct = default) =>
        _db.QuerySingleOrDefaultAsync<PostCrawlRunRow>(
            """
            WITH next_run AS (
                SELECT TOP (1) *
                FROM crawl_post_runs WITH (UPDLOCK, READPAST, ROWLOCK)
                WHERE (status = N'Pending' AND next_attempt_at <= @now)
                   OR (status = N'Running' AND lease_until < @now)
                ORDER BY next_attempt_at
            )
            UPDATE next_run SET status = N'Running', lease_until = @leaseUntil, updated_at = SYSDATETIMEOFFSET()
            OUTPUT inserted.id AS Id, inserted.organization_id AS OrganizationId, inserted.website_id AS WebsiteId,
                   inserted.crawl_job_id AS CrawlJobId, inserted.modules_json AS ModulesJson, inserted.stage AS Stage,
                   inserted.status AS Status, inserted.results_json AS ResultsJson, inserted.attempt_count AS AttemptCount,
                   inserted.next_attempt_at AS NextAttemptAt, inserted.created_at AS CreatedAt;
            """,
            new { now, leaseUntil }, ct);

    public Task SaveAsync(Guid id, string stage, string status, string? resultsJson, int attemptCount, DateTimeOffset nextAttemptAt,
        DateTimeOffset? completedAt, CancellationToken ct = default) =>
        _db.ExecuteAsync(
            """
            UPDATE crawl_post_runs
            SET stage = @stage, status = @status, results_json = @resultsJson, attempt_count = @attemptCount,
                next_attempt_at = @nextAttemptAt, completed_at = @completedAt, lease_until = NULL, updated_at = SYSDATETIMEOFFSET()
            WHERE id = @id
            """,
            new { id, stage, status, resultsJson, attemptCount, nextAttemptAt, completedAt }, ct);

    public async Task<int> CountActiveModuleRunsAsync(Guid organizationId, Guid crawlJobId, CancellationToken ct = default) =>
        await _db.QuerySingleOrDefaultAsync<int>(
            """
            SELECT
                (SELECT COUNT(*) FROM seo_metadata_evaluations  WHERE organization_id = @organizationId AND crawl_job_id = @crawlJobId AND status IN (N'Pending', N'Running'))
              + (SELECT COUNT(*) FROM seo_content_analysis_runs WHERE organization_id = @organizationId AND crawl_job_id = @crawlJobId AND status IN (N'Pending', N'Running'))
              + (SELECT COUNT(*) FROM seo_link_image_runs       WHERE organization_id = @organizationId AND crawl_job_id = @crawlJobId AND status IN (N'Pending', N'Running'))
              + (SELECT COUNT(*) FROM seo_sitemap_runs          WHERE organization_id = @organizationId AND crawl_job_id = @crawlJobId AND status IN (N'Pending', N'Running'))
              + (SELECT COUNT(*) FROM seo_structured_data_runs  WHERE organization_id = @organizationId AND crawl_job_id = @crawlJobId AND status IN (N'Pending', N'Running'))
            """,
            new { organizationId, crawlJobId }, ct);

    public Task<PostCrawlRunRow?> GetByJobAsync(Guid organizationId, Guid crawlJobId, CancellationToken ct = default) =>
        _db.QuerySingleOrDefaultAsync<PostCrawlRunRow>(
            """
            SELECT id AS Id, organization_id AS OrganizationId, website_id AS WebsiteId, crawl_job_id AS CrawlJobId, modules_json AS ModulesJson,
                   stage AS Stage, status AS Status, results_json AS ResultsJson, attempt_count AS AttemptCount,
                   next_attempt_at AS NextAttemptAt, created_at AS CreatedAt, completed_at AS CompletedAt -- GAP-08
            FROM crawl_post_runs
            WHERE organization_id = @organizationId AND crawl_job_id = @crawlJobId
            """,
            new { organizationId, crawlJobId }, ct);
}

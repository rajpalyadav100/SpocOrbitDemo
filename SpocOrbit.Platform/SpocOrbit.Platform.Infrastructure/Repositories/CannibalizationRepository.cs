using Microsoft.Data.SqlClient;
using SpocOrbit.Platform.Application.Models.Keywords;
using SpocOrbit.Platform.Application.Ports.Out;
using SpocOrbit.Platform.Infrastructure.PersistentAdapters.SqlServer;

namespace SpocOrbit.Platform.Infrastructure.Repositories;

/// <summary>
/// BE-ON-010: Dapper access for cannibalization candidates, their review history and the analysis run queue. Every query filters <c>organization_id</c>
/// and <c>website_id</c>. Candidate changes and their history rows run in one transaction. The run queue follows the DG-ON-006 pattern (filtered unique
/// active-run index, <c>UPDLOCK, READPAST</c> claim with a lease). All user input is a parameter; SQL text is constant.
/// </summary>
public sealed class CannibalizationRepository : ICannibalizationRepository
{
    private const string Columns =
        """
        c.id AS Id, c.website_id AS WebsiteId, c.keyword_id AS KeywordId, k.keyword_text AS Keyword, c.crawl_job_id AS CrawlJobId,
        c.fingerprint AS Fingerprint, c.status AS Status, c.impact_level AS ImpactLevel, c.search_intent AS SearchIntent,
        c.similarity_score AS SimilarityScore, c.detection_reason AS DetectionReason, c.recommended_action AS RecommendedAction,
        c.evidence_json AS EvidenceJson, c.review_notes AS ReviewNotes, c.reviewed_by AS ReviewedBy, c.reviewed_at AS ReviewedAt,
        c.finding_id AS FindingId, c.first_detected_at AS FirstDetectedAt, c.last_detected_at AS LastDetectedAt
        """;

    private const string From =
        """
        FROM seo_keyword_cannibalization c
        JOIN seo_keywords k ON k.id = c.keyword_id AND k.organization_id = c.organization_id
        """;

    // Default (no status filter) lists detected candidates, i.e. not Resolved; "All" lists every status.
    private const string ListFilter =
        """
        WHERE c.organization_id = @organizationId AND c.website_id = @websiteId
          AND ((@status IS NULL AND c.status <> N'Resolved') OR @status = N'All' OR c.status = @status)
          AND (@intent IS NULL OR c.search_intent = @intent)
          AND (@impact IS NULL OR c.impact_level = @impact)
          AND (@minSimilarity IS NULL OR c.similarity_score >= @minSimilarity)
          AND (@maxSimilarity IS NULL OR c.similarity_score <= @maxSimilarity)
          AND (@auditId IS NULL OR c.crawl_job_id = @auditId)
          AND (@like IS NULL OR k.keyword_text LIKE @like ESCAPE N'\' OR c.evidence_json LIKE @like ESCAPE N'\')
        """;

    private readonly DapperDataAccess _db;
    public CannibalizationRepository(DapperDataAccess db) => _db = db;

    public async Task<(Guid Id, bool Created)> TryEnqueueAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, Guid? requestedBy, DateTimeOffset now,
        CancellationToken ct = default)
    {
        try
        {
            var row = await _db.QuerySingleOrDefaultAsync<EnqueueRow>(
                """
                DECLARE @existing UNIQUEIDENTIFIER = (
                    SELECT TOP (1) id FROM seo_cannibalization_runs
                    WHERE organization_id = @organizationId AND website_id = @websiteId AND crawl_job_id = @crawlJobId
                      AND status IN (N'Pending', N'Running'));
                IF @existing IS NOT NULL
                    SELECT @existing AS Id, CAST(0 AS BIT) AS Created;
                ELSE
                BEGIN
                    INSERT INTO seo_cannibalization_runs (id, organization_id, website_id, crawl_job_id, status, requested_by, requested_at)
                    VALUES (@id, @organizationId, @websiteId, @crawlJobId, N'Pending', @requestedBy, @now);
                    SELECT @id AS Id, CAST(1 AS BIT) AS Created;
                END
                """, new { id = Guid.NewGuid(), organizationId, websiteId, crawlJobId, requestedBy, now }, ct);
            return (row!.Id, row.Created);
        }
        catch (SqlException ex) when (ex.Number is 2601 or 2627)
        {
            // Lost the race against a concurrent submission: the unique active-run index guarantees there is one to return.
            var existing = await GetActiveRunAsync(organizationId, websiteId, crawlJobId, ct);
            if (existing is null) throw;
            return (existing.Id, false);
        }
    }

    public Task<CannibalizationWorkItem?> ClaimNextAsync(DateTimeOffset now, DateTimeOffset leaseCutoff, CancellationToken ct = default) =>
        _db.QuerySingleOrDefaultAsync<CannibalizationWorkItem>(
            """
            WITH next AS (
                SELECT TOP (1) id FROM seo_cannibalization_runs WITH (UPDLOCK, READPAST, ROWLOCK)
                WHERE status = N'Pending' OR (status = N'Running' AND claimed_at <= @leaseCutoff)
                ORDER BY requested_at)
            UPDATE e SET status = N'Running', claimed_at = @now, started_at = COALESCE(e.started_at, @now), attempt_count = e.attempt_count + 1
            OUTPUT inserted.id AS Id, inserted.organization_id AS OrganizationId, inserted.website_id AS WebsiteId, inserted.crawl_job_id AS CrawlJobId,
                   inserted.attempt_count AS AttemptCount
            FROM seo_cannibalization_runs e JOIN next n ON n.id = e.id
            """, new { now, leaseCutoff }, ct);

    public Task CompleteAsync(Guid runId, int candidatesFound, DateTimeOffset now, CancellationToken ct = default) =>
        _db.ExecuteAsync(
            """
            UPDATE seo_cannibalization_runs
            SET status = N'Completed', candidates_found = @candidatesFound, error_code = NULL, completed_at = @now
            WHERE id = @runId AND status = N'Running'
            """, new { runId, candidatesFound, now }, ct);

    public Task RequeueAsync(Guid runId, string errorCode, CancellationToken ct = default) =>
        _db.ExecuteAsync(
            """
            UPDATE seo_cannibalization_runs SET status = N'Pending', error_code = @errorCode, claimed_at = NULL
            WHERE id = @runId AND status = N'Running'
            """, new { runId, errorCode }, ct);

    public Task FailAsync(Guid runId, string errorCode, DateTimeOffset now, CancellationToken ct = default) =>
        _db.ExecuteAsync(
            """
            UPDATE seo_cannibalization_runs SET status = N'Failed', error_code = @errorCode, completed_at = @now
            WHERE id = @runId AND status IN (N'Pending', N'Running')
            """, new { runId, errorCode, now }, ct);

    public Task<CannibalizationRunRow?> GetActiveRunAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, CancellationToken ct = default) =>
        _db.QuerySingleOrDefaultAsync<CannibalizationRunRow>(
            """
            SELECT TOP (1) id AS Id, crawl_job_id AS CrawlJobId, status AS Status
            FROM seo_cannibalization_runs
            WHERE organization_id = @organizationId AND website_id = @websiteId AND crawl_job_id = @crawlJobId AND status IN (N'Pending', N'Running')
            """, new { organizationId, websiteId, crawlJobId }, ct);

    public async Task UpsertCandidatesAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, IReadOnlyList<CandidateUpsert> candidates, DateTimeOffset now,
        CancellationToken ct = default)
    {
        foreach (var c in candidates)
        {
            // One transaction per candidate: the row and its "Detected" history entry succeed or fail together.
            await _db.ExecuteAsync(
                """
                SET XACT_ABORT ON;
                BEGIN TRAN;
                DECLARE @existingId UNIQUEIDENTIFIER, @existingStatus NVARCHAR(20);
                SELECT @existingId = id, @existingStatus = status
                FROM seo_keyword_cannibalization WITH (UPDLOCK, HOLDLOCK)
                WHERE organization_id = @organizationId AND website_id = @websiteId AND fingerprint = @fingerprint;
                IF @existingId IS NULL
                BEGIN
                    INSERT INTO seo_keyword_cannibalization
                        (id, organization_id, website_id, keyword_id, crawl_job_id, fingerprint, status, impact_level, search_intent, similarity_score,
                         competing_pages, detection_reason, recommended_action, evidence_json, first_detected_at, last_detected_at)
                    VALUES (@id, @organizationId, @websiteId, @keywordId, @crawlJobId, @fingerprint, N'Open', @impactLevel, @searchIntent, @similarityScore,
                            @competingPages, @detectionReason, @recommendedAction, @evidenceJson, @now, @now);
                    INSERT INTO seo_keyword_cannibalization_history (id, organization_id, website_id, candidate_id, action, previous_status, new_status, changed_at)
                    VALUES (NEWID(), @organizationId, @websiteId, @id, N'Detected', NULL, N'Open', @now);
                END
                ELSE
                BEGIN
                    UPDATE seo_keyword_cannibalization
                    SET crawl_job_id = @crawlJobId, impact_level = @impactLevel, search_intent = @searchIntent, similarity_score = @similarityScore,
                        competing_pages = @competingPages, detection_reason = @detectionReason, recommended_action = @recommendedAction,
                        evidence_json = @evidenceJson, last_detected_at = @now,
                        status = CASE WHEN status = N'Resolved' THEN N'Open' ELSE status END
                    WHERE id = @existingId;
                    IF @existingStatus = N'Resolved'
                        INSERT INTO seo_keyword_cannibalization_history (id, organization_id, website_id, candidate_id, action, previous_status, new_status, changed_at)
                        VALUES (NEWID(), @organizationId, @websiteId, @existingId, N'Detected', N'Resolved', N'Open', @now);
                END
                COMMIT;
                """,
                new
                {
                    id = Guid.NewGuid(), organizationId, websiteId, crawlJobId, keywordId = c.KeywordId, fingerprint = c.Fingerprint,
                    impactLevel = c.ImpactLevel, searchIntent = c.SearchIntent, similarityScore = c.SimilarityScore, competingPages = c.CompetingPages,
                    detectionReason = c.DetectionReason, recommendedAction = c.RecommendedAction, evidenceJson = c.EvidenceJson, now
                }, ct);
        }
    }

    public Task<int> ResolveMissingAsync(Guid organizationId, Guid websiteId, IReadOnlyList<string> detectedFingerprints, DateTimeOffset now,
        CancellationToken ct = default) =>
        _db.QuerySingleOrDefaultAsync<int>(
            """
            SET XACT_ABORT ON;
            BEGIN TRAN;
            DECLARE @resolved TABLE (id UNIQUEIDENTIFIER, organization_id UNIQUEIDENTIFIER, website_id UNIQUEIDENTIFIER, previous_status NVARCHAR(20));
            UPDATE c SET status = N'Resolved'
            OUTPUT inserted.id, inserted.organization_id, inserted.website_id, deleted.status INTO @resolved
            FROM seo_keyword_cannibalization c
            WHERE c.organization_id = @organizationId AND c.website_id = @websiteId AND c.status IN (N'Open', N'InReview')
              AND c.fingerprint NOT IN @detectedFingerprints;
            INSERT INTO seo_keyword_cannibalization_history (id, organization_id, website_id, candidate_id, action, previous_status, new_status, changed_at)
            SELECT NEWID(), organization_id, website_id, id, N'AutoResolved', previous_status, N'Resolved', @now FROM @resolved;
            SELECT COUNT(*) FROM @resolved;
            COMMIT;
            """, new { organizationId, websiteId, detectedFingerprints, now }, ct);

    public async Task<(IReadOnlyList<CannibalizationRow> Items, long Total)> ListAsync(Guid organizationId, Guid websiteId, CannibalizationFilter filter,
        int offset, int take, CancellationToken ct = default)
    {
        var param = new
        {
            organizationId, websiteId, status = filter.Status, intent = filter.Intent, impact = filter.Impact,
            minSimilarity = filter.MinSimilarity, maxSimilarity = filter.MaxSimilarity, auditId = filter.AuditId, like = LikePattern(filter.Search),
            offset, take
        };
        var total = await _db.QuerySingleOrDefaultAsync<long>($"SELECT COUNT(*) {From} {ListFilter}", param, ct);
        var items = await _db.QueryAsync<CannibalizationRow>(
            $"""
             SELECT {Columns} {From} {ListFilter}
             ORDER BY {OrderBy(filter)}
             OFFSET @offset ROWS FETCH NEXT @take ROWS ONLY
             """, param, ct);
        return (items, total);
    }

    public Task<CannibalizationRow?> GetAsync(Guid organizationId, Guid websiteId, Guid candidateId, CancellationToken ct = default) =>
        _db.QuerySingleOrDefaultAsync<CannibalizationRow>(
            $"""
             SELECT {Columns} {From}
             WHERE c.id = @candidateId AND c.organization_id = @organizationId AND c.website_id = @websiteId
             """, new { organizationId, websiteId, candidateId }, ct);

    public Task<IReadOnlyList<CannibalizationHistoryRow>> ListHistoryAsync(Guid organizationId, Guid websiteId, Guid candidateId, CancellationToken ct = default) =>
        _db.QueryAsync<CannibalizationHistoryRow>(
            """
            SELECT h.action AS Action, h.previous_status AS PreviousStatus, h.new_status AS NewStatus, h.note AS Note, h.changed_by AS ChangedBy, h.changed_at AS ChangedAt
            FROM seo_keyword_cannibalization_history h
            WHERE h.candidate_id = @candidateId AND h.organization_id = @organizationId AND h.website_id = @websiteId
            ORDER BY h.changed_at DESC, h.id
            """, new { organizationId, websiteId, candidateId }, ct);

    public Task<IReadOnlyList<CannibalizationCountRow>> CountByIntentAsync(Guid organizationId, Guid websiteId, CancellationToken ct = default) =>
        _db.QueryAsync<CannibalizationCountRow>(
            """
            SELECT c.search_intent AS SearchIntent, COUNT(*) AS Count
            FROM seo_keyword_cannibalization c
            WHERE c.organization_id = @organizationId AND c.website_id = @websiteId AND c.status <> N'Resolved'
            GROUP BY c.search_intent
            """, new { organizationId, websiteId }, ct);

    public Task UpdateReviewAsync(Guid organizationId, Guid websiteId, Guid candidateId, string status, string? notes, string action, string previousStatus,
        Guid? userId, DateTimeOffset now, CancellationToken ct = default) =>
        _db.ExecuteAsync(
            """
            SET XACT_ABORT ON;
            BEGIN TRAN;
            UPDATE seo_keyword_cannibalization
            SET status = @status, review_notes = COALESCE(@notes, review_notes), reviewed_by = @userId, reviewed_at = @now
            WHERE id = @candidateId AND organization_id = @organizationId AND website_id = @websiteId;
            INSERT INTO seo_keyword_cannibalization_history (id, organization_id, website_id, candidate_id, action, previous_status, new_status, note, changed_by, changed_at)
            VALUES (NEWID(), @organizationId, @websiteId, @candidateId, @action, @previousStatus, @status, @notes, @userId, @now);
            COMMIT;
            """, new { organizationId, websiteId, candidateId, status, notes, action, previousStatus, userId, now }, ct);

    public async Task<Guid> UpsertFindingAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, string ruleCode, string ruleVersion, int category,
        int severity, string url, string? evidence, string description, string fingerprint, CancellationToken ct = default)
    {
        // Same MERGE contract as the other analyses: unique (website_id, fingerprint); a recurring finding is updated, never duplicated.
        await _db.ExecuteAsync(
            """
            MERGE seo_findings WITH (HOLDLOCK) AS t
            USING (SELECT @websiteId AS website_id, @fingerprint AS fingerprint) AS s
                ON t.website_id = s.website_id AND t.fingerprint = s.fingerprint
            WHEN MATCHED THEN
                UPDATE SET crawl_job_id = @crawlJobId, category = @category, severity = @severity, url = @url, evidence = @evidence,
                    description = @description, last_seen_at = SYSDATETIMEOFFSET(), updated_at = SYSDATETIMEOFFSET()
            WHEN NOT MATCHED THEN
                INSERT (id, organization_id, website_id, crawl_job_id, rule_code, rule_version, category, severity, url, evidence, description, fingerprint, status)
                VALUES (@id, @organizationId, @websiteId, @crawlJobId, @ruleCode, @ruleVersion, @category, @severity, @url, @evidence, @description, @fingerprint, 0);
            """,
            new { id = Guid.NewGuid(), organizationId, websiteId, crawlJobId, ruleCode, ruleVersion, category, severity, url, evidence, description, fingerprint }, ct);

        return await _db.QuerySingleOrDefaultAsync<Guid>(
            "SELECT id FROM seo_findings WHERE organization_id = @organizationId AND website_id = @websiteId AND fingerprint = @fingerprint",
            new { organizationId, websiteId, fingerprint }, ct);
    }

    public Task SetFindingAsync(Guid organizationId, Guid websiteId, Guid candidateId, Guid findingId, Guid? userId, DateTimeOffset now,
        CancellationToken ct = default) =>
        _db.ExecuteAsync(
            """
            SET XACT_ABORT ON;
            BEGIN TRAN;
            UPDATE seo_keyword_cannibalization SET finding_id = @findingId
            WHERE id = @candidateId AND organization_id = @organizationId AND website_id = @websiteId;
            INSERT INTO seo_keyword_cannibalization_history (id, organization_id, website_id, candidate_id, action, changed_by, changed_at)
            VALUES (NEWID(), @organizationId, @websiteId, @candidateId, N'FixTaskCreated', @userId, @now);
            COMMIT;
            """, new { organizationId, websiteId, candidateId, findingId, userId, now }, ct);

    /// <summary>Whitelisted ORDER BY (never built from user text); always ends with a unique tiebreaker.</summary>
    private static string OrderBy(CannibalizationFilter f)
    {
        var dir = f.Descending ? "DESC" : "ASC";
        return f.SortBy?.ToLowerInvariant() switch
        {
            "keyword" => $"k.keyword_text {dir}, c.id",
            "similarity" => $"c.similarity_score {dir}, k.keyword_text, c.id",
            "impact" => $"CASE c.impact_level WHEN N'High' THEN 3 WHEN N'Medium' THEN 2 ELSE 1 END {dir}, k.keyword_text, c.id",
            "status" => $"c.status {dir}, k.keyword_text, c.id",
            "lastdetected" => $"c.last_detected_at {dir}, c.id",
            _ => "c.last_detected_at DESC, c.id"
        };
    }

    private static string? LikePattern(string? term)
    {
        if (string.IsNullOrWhiteSpace(term)) return null;
        var escaped = term.Trim().Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_").Replace("[", "\\[");
        return $"%{escaped}%";
    }

    private sealed class EnqueueRow
    {
        public Guid Id { get; set; }
        public bool Created { get; set; }
    }
}

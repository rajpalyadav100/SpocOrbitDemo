using System.Text.Json;
using Dapper;
using Microsoft.Data.SqlClient;
using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.StructuredData;
using SpocOrbit.Platform.Application.Ports.Out;
using SpocOrbit.Platform.Infrastructure.PersistentAdapters.SqlServer;

namespace SpocOrbit.Platform.Infrastructure.Repositories;

/// <summary>
/// BE-ON-009: Dapper access for Structured Data analysis. Crawl pages and page facts have no tenant column of their own, so those reads are joined to
/// <c>crawl_jobs</c> and filtered by organization, website and audit; entity rows, runs and findings filter <c>organization_id</c> directly. All user input is a
/// parameter; SQL text is constant (sort fields come from allow-lists). Nothing is deleted: re-processing an audit only updates entities by
/// (crawl_page_id, entity_key).
/// </summary>
public sealed class StructuredDataRepository : IStructuredDataRepository
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private readonly DapperDataAccess _db;
    public StructuredDataRepository(DapperDataAccess db) => _db = db;

    public Task<int> CountPagesWithFactsAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, CancellationToken ct = default) =>
        _db.QuerySingleOrDefaultAsync<int>(
            """
            SELECT COUNT(*)
            FROM SEO_PageFacts pf
            JOIN crawl_pages p ON p.id = pf.crawl_page_id
            JOIN crawl_jobs j ON j.id = p.crawl_job_id
            WHERE j.organization_id = @organizationId AND j.website_id = @websiteId AND p.crawl_job_id = @crawlJobId AND pf.extraction_status = 1
            """, new { organizationId, websiteId, crawlJobId }, ct);

    // ---- run queue ----

    private sealed class EnqueueRow
    {
        public Guid Id { get; set; }
        public bool Created { get; set; }
    }

    public async Task<(Guid Id, bool Created)> TryEnqueueAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, DateTimeOffset now, string validatorVersion,
        string ruleSetVersion, CancellationToken ct = default)
    {
        try
        {
            var row = await _db.QuerySingleOrDefaultAsync<EnqueueRow>(
                """
                DECLARE @existing UNIQUEIDENTIFIER = (
                    SELECT TOP (1) id FROM seo_structured_data_runs
                    WHERE organization_id = @organizationId AND website_id = @websiteId AND crawl_job_id = @crawlJobId AND status IN (N'Pending', N'Running'));
                IF @existing IS NOT NULL
                    SELECT @existing AS Id, CAST(0 AS BIT) AS Created;
                ELSE
                BEGIN
                    INSERT INTO seo_structured_data_runs (id, organization_id, website_id, crawl_job_id, validator_version, rule_set_version, status, requested_at)
                    VALUES (@id, @organizationId, @websiteId, @crawlJobId, @validatorVersion, @ruleSetVersion, N'Pending', @now);
                    SELECT @id AS Id, CAST(1 AS BIT) AS Created;
                END
                """, new { id = Guid.NewGuid(), organizationId, websiteId, crawlJobId, validatorVersion, ruleSetVersion, now }, ct);
            return (row!.Id, row.Created);
        }
        catch (SqlException ex) when (ex.Number is 2601 or 2627)
        {
            var existing = await GetActiveAsync(organizationId, websiteId, crawlJobId, ct);
            if (existing is null) throw;
            return (existing.Id, false);
        }
    }

    public Task<StructuredDataWorkItem?> ClaimNextAsync(DateTimeOffset now, DateTimeOffset leaseCutoff, CancellationToken ct = default) =>
        _db.QuerySingleOrDefaultAsync<StructuredDataWorkItem>(
            """
            WITH next AS (
                SELECT TOP (1) id FROM seo_structured_data_runs WITH (UPDLOCK, READPAST, ROWLOCK)
                WHERE status = N'Pending' OR (status = N'Running' AND claimed_at <= @leaseCutoff)
                ORDER BY requested_at)
            UPDATE e SET status = N'Running', claimed_at = @now, started_at = COALESCE(e.started_at, @now), attempt_count = e.attempt_count + 1
            OUTPUT inserted.id AS Id, inserted.organization_id AS OrganizationId, inserted.website_id AS WebsiteId, inserted.crawl_job_id AS CrawlJobId,
                   inserted.attempt_count AS AttemptCount
            FROM seo_structured_data_runs e JOIN next n ON n.id = e.id
            """, new { now, leaseCutoff }, ct);

    public Task UpdateProgressAsync(Guid runId, string phase, int pagesTotal, int pagesProcessed, int pagesFailed, int entityCount, DateTimeOffset now, CancellationToken ct = default) =>
        _db.ExecuteAsync(
            """
            UPDATE seo_structured_data_runs
            SET phase = @phase, pages_total = @pagesTotal, pages_processed = @pagesProcessed, pages_failed = @pagesFailed, entity_count = @entityCount, claimed_at = @now
            WHERE id = @runId AND status = N'Running'
            """, new { runId, phase, pagesTotal, pagesProcessed, pagesFailed, entityCount, now }, ct);

    public Task CompleteAsync(Guid runId, string status, int issueCount, string resultsJson, DateTimeOffset completedAt, CancellationToken ct = default) =>
        _db.ExecuteAsync(
            """
            UPDATE seo_structured_data_runs
            SET status = @status, phase = NULL, issue_count = @issueCount, results_json = @resultsJson, error_code = NULL, completed_at = @completedAt
            WHERE id = @runId AND status = N'Running'
            """, new { runId, status, issueCount, resultsJson, completedAt }, ct);

    public Task RequeueAsync(Guid runId, string errorCode, CancellationToken ct = default) =>
        _db.ExecuteAsync(
            """
            UPDATE seo_structured_data_runs SET status = N'Pending', phase = NULL, error_code = @errorCode, claimed_at = NULL
            WHERE id = @runId AND status = N'Running'
            """, new { runId, errorCode }, ct);

    public Task FailAsync(Guid runId, string errorCode, DateTimeOffset completedAt, CancellationToken ct = default) =>
        _db.ExecuteAsync(
            """
            UPDATE seo_structured_data_runs SET status = N'Failed', error_code = @errorCode, completed_at = @completedAt
            WHERE id = @runId AND status IN (N'Pending', N'Running')
            """, new { runId, errorCode, completedAt }, ct);

    private const string RunColumns =
        """
        id AS Id, crawl_job_id AS CrawlJobId, validator_version AS ValidatorVersion, rule_set_version AS RuleSetVersion, status AS Status, phase AS Phase,
        issue_count AS IssueCount, results_json AS ResultsJson, requested_at AS RequestedAt, completed_at AS CompletedAt
        """;

    public Task<StructuredDataRunRow?> GetLatestCompletedAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, CancellationToken ct = default) =>
        _db.QuerySingleOrDefaultAsync<StructuredDataRunRow>(
            $"""
             SELECT TOP (1) {RunColumns}
             FROM seo_structured_data_runs
             WHERE organization_id = @organizationId AND website_id = @websiteId AND crawl_job_id = @crawlJobId AND status IN (N'Completed', N'CompletedWithErrors')
             ORDER BY completed_at DESC, id
             """, new { organizationId, websiteId, crawlJobId }, ct);

    public Task<StructuredDataRunRow?> GetActiveAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, CancellationToken ct = default) =>
        _db.QuerySingleOrDefaultAsync<StructuredDataRunRow>(
            $"""
             SELECT TOP (1) {RunColumns}
             FROM seo_structured_data_runs
             WHERE organization_id = @organizationId AND website_id = @websiteId AND crawl_job_id = @crawlJobId AND status IN (N'Pending', N'Running')
             ORDER BY requested_at DESC, id
             """, new { organizationId, websiteId, crawlJobId }, ct);

    public Task<IReadOnlyList<StructuredDataRunRow>> ListLatestPerAuditAsync(Guid organizationId, Guid websiteId, int take, CancellationToken ct = default) =>
        _db.QueryAsync<StructuredDataRunRow>(
            $"""
             WITH ranked AS (
                 SELECT *, ROW_NUMBER() OVER (PARTITION BY crawl_job_id ORDER BY completed_at DESC, id) AS rn
                 FROM seo_structured_data_runs
                 WHERE organization_id = @organizationId AND website_id = @websiteId AND status IN (N'Completed', N'CompletedWithErrors'))
             SELECT TOP (@take) {RunColumns}
             FROM ranked WHERE rn = 1
             ORDER BY completed_at DESC, id
             """, new { organizationId, websiteId, take }, ct);

    // ---- processing ----

    public Task<IReadOnlyList<StructuredDataFactsRow>> LoadFactsBatchAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, Guid? afterPageId, int take, CancellationToken ct = default) =>
        _db.QueryAsync<StructuredDataFactsRow>(
            """
            SELECT TOP (@take) p.id AS CrawlPageId, p.url AS Url, pf.structured_data_json AS StructuredDataJson, pf.content_hash AS ContentHash
            FROM SEO_PageFacts pf
            JOIN crawl_pages p ON p.id = pf.crawl_page_id
            JOIN crawl_jobs j ON j.id = p.crawl_job_id
            WHERE j.organization_id = @organizationId AND j.website_id = @websiteId AND p.crawl_job_id = @crawlJobId AND pf.extraction_status = 1
              AND (@afterPageId IS NULL OR p.id > @afterPageId)
            ORDER BY p.id
            """, new { organizationId, websiteId, crawlJobId, afterPageId, take }, ct);

    public async Task<IReadOnlyDictionary<string, Guid>> UpsertEntitiesAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, IReadOnlyList<StructuredDataEntityUpsert> rows,
        DateTimeOffset now, CancellationToken ct = default)
    {
        if (rows.Count == 0) return new Dictionary<string, Guid>();
        var json = JsonSerializer.Serialize(rows, Json);

        // MERGE on the unique (crawl_page_id, entity_key): the same crawl processed again updates the row instead of inserting a duplicate.
        var ids = await _db.QueryAsync<IdRow>(
            """
            DECLARE @out TABLE (id UNIQUEIDENTIFIER, entity_key NVARCHAR(64));
            MERGE dbo.SEO_StructuredData WITH (HOLDLOCK) AS t
            USING (
                SELECT * FROM OPENJSON(@json) WITH (
                    crawlPageId uniqueidentifier '$.crawlPageId', pageUrl nvarchar(2048) '$.pageUrl', sourceFormat nvarchar(20) '$.sourceFormat', entityKey nvarchar(64) '$.entityKey',
                    schemaType nvarchar(200) '$.schemaType', originalType nvarchar(500) '$.originalType', typeSupport tinyint '$.typeSupport', entityName nvarchar(500) '$.entityName',
                    entityIdentifier nvarchar(1000) '$.entityIdentifier', rawData nvarchar(max) '$.rawData', normalizedData nvarchar(max) '$.normalizedData',
                    parsingStatus tinyint '$.parsingStatus', validationStatus tinyint '$.validationStatus', richResultStatus tinyint '$.richResultStatus',
                    validationSource nvarchar(100) '$.validationSource', validatorVersion nvarchar(40) '$.validatorVersion', parseIssues nvarchar(max) '$.parseIssues',
                    validationErrors nvarchar(max) '$.validationErrors', validationWarnings nvarchar(max) '$.validationWarnings', propertyResults nvarchar(max) '$.propertyResults',
                    findingsJson nvarchar(max) '$.findingsJson', issueCount int '$.issueCount', contentHash nvarchar(64) '$.contentHash')) AS s
                ON t.crawl_page_id = s.crawlPageId AND t.entity_key = s.entityKey
            WHEN MATCHED THEN UPDATE SET
                page_url = s.pageUrl, schema_type = s.schemaType, original_type = s.originalType, type_support = s.typeSupport, entity_name = s.entityName,
                entity_identifier = s.entityIdentifier, raw_data = s.rawData, normalized_data = s.normalizedData, parsing_status = s.parsingStatus,
                validation_status = s.validationStatus, rich_result_status = s.richResultStatus, validation_source = s.validationSource, validator_version = s.validatorVersion,
                parse_issues = s.parseIssues, validation_errors = s.validationErrors, validation_warnings = s.validationWarnings, property_results = s.propertyResults,
                findings_json = s.findingsJson, issue_count = s.issueCount, content_hash = s.contentHash, detected_at = @now, updated_at = SYSDATETIMEOFFSET()
            WHEN NOT MATCHED THEN INSERT
                (id, organization_id, website_id, crawl_job_id, crawl_page_id, page_url, source_format, entity_key, schema_type, original_type, type_support, entity_name,
                 entity_identifier, raw_data, normalized_data, parsing_status, validation_status, rich_result_status, validation_source, validator_version, parse_issues,
                 validation_errors, validation_warnings, property_results, findings_json, issue_count, content_hash, detected_at)
                VALUES (NEWID(), @organizationId, @websiteId, @crawlJobId, s.crawlPageId, s.pageUrl, s.sourceFormat, s.entityKey, s.schemaType, s.originalType, s.typeSupport,
                        s.entityName, s.entityIdentifier, s.rawData, s.normalizedData, s.parsingStatus, s.validationStatus, s.richResultStatus, s.validationSource,
                        s.validatorVersion, s.parseIssues, s.validationErrors, s.validationWarnings, s.propertyResults, s.findingsJson, s.issueCount, s.contentHash, @now)
            OUTPUT inserted.id, inserted.entity_key INTO @out;
            SELECT id AS Id, entity_key AS EntityKey FROM @out;
            """, new { json, organizationId, websiteId, crawlJobId, now }, ct);
        return ids.ToDictionary(r => r.EntityKey, r => r.Id);
    }

    private sealed class IdRow
    {
        public Guid Id { get; set; }
        public string EntityKey { get; set; } = string.Empty;
    }

    // Same MERGE contract as LinksImagesRepository.UpsertFindingAsync (unique (website_id, fingerprint); Resolved recurs -> Open + regressed, Ignored stays ignored).
    public Task UpsertFindingAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, string ruleCode, string ruleVersion, int category, int severity, string url,
        string? evidence, string description, string fingerprint, CancellationToken ct = default) =>
        _db.ExecuteAsync(
            $"""
            MERGE seo_findings WITH (HOLDLOCK) AS t
            USING (SELECT @websiteId AS website_id, @fingerprint AS fingerprint) AS s
                ON t.website_id = s.website_id AND t.fingerprint = s.fingerprint
            WHEN MATCHED THEN
                UPDATE SET crawl_job_id = @crawlJobId, category = @category, severity = @severity, url = @url, evidence = @evidence, description = @description,
                    status = CASE WHEN t.status = 1 THEN 0 ELSE t.status END,
                    regressed_at = CASE WHEN t.status = 1 THEN SYSDATETIMEOFFSET() ELSE t.regressed_at END,
                    resolution_id = CASE WHEN t.status = 1 THEN NULL ELSE t.resolution_id END,
                    last_seen_at = SYSDATETIMEOFFSET(), updated_at = SYSDATETIMEOFFSET()
            WHEN NOT MATCHED THEN
                INSERT (id, organization_id, website_id, crawl_job_id, rule_code, rule_version, category, severity, url, evidence, description, fingerprint, status)
                VALUES (@id, @organizationId, @websiteId, @crawlJobId, @ruleCode, @ruleVersion, @category, @severity, @url, @evidence, @description, @fingerprint, 0);

            {ResolutionSql.ReopenAfterScan}
            """,
            new { id = Guid.NewGuid(), organizationId, websiteId, crawlJobId, ruleCode, ruleVersion, category, severity, url, evidence, description, fingerprint }, ct);

    public Task<IReadOnlyList<StructuredDataFindingDateRow>> ListFindingDatesAsync(Guid organizationId, Guid websiteId, CancellationToken ct = default) =>
        _db.QueryAsync<StructuredDataFindingDateRow>(
            """
            SELECT rule_code AS RuleCode, MIN(first_seen_at) AS FirstSeenAt, MAX(last_seen_at) AS LastSeenAt
            FROM seo_findings
            WHERE organization_id = @organizationId AND website_id = @websiteId AND rule_code LIKE N'SD-%'
            GROUP BY rule_code ORDER BY rule_code
            """, new { organizationId, websiteId }, ct);

    public Task<IReadOnlyList<StructuredDataRuleStatusRow>> ListRuleStatusesAsync(Guid organizationId, Guid websiteId, CancellationToken ct = default) =>
        _db.QueryAsync<StructuredDataRuleStatusRow>(
            """
            SELECT rule_code AS RuleCode,
                   SUM(CASE WHEN status = 0 THEN 1 ELSE 0 END) AS OpenCount,
                   SUM(CASE WHEN status = 1 THEN 1 ELSE 0 END) AS ResolvedCount,
                   SUM(CASE WHEN status = 2 THEN 1 ELSE 0 END) AS IgnoredCount,
                   -- GAP-18: the unified status shared by every lifecycle issue of the rule (null when they differ or none exists yet).
                   (SELECT CASE WHEN MIN(s.review_status) = MAX(s.review_status) THEN MIN(s.review_status) END
                    FROM seo_issue_lifecycle_state s
                    WHERE s.organization_id = @organizationId AND s.website_id = @websiteId AND s.rule_code = f.rule_code) AS ReviewStatus
            FROM seo_findings f
            WHERE organization_id = @organizationId AND website_id = @websiteId AND rule_code LIKE N'SD-%'
            GROUP BY rule_code ORDER BY rule_code
            """, new { organizationId, websiteId }, ct);

    public Task<int> SetRuleStatusAsync(Guid organizationId, Guid websiteId, string ruleCode, int status, CancellationToken ct = default) =>
        _db.ExecuteAsync(
            """
            UPDATE seo_findings
            SET status = @status, regressed_at = NULL, updated_at = SYSDATETIMEOFFSET()
            WHERE organization_id = @organizationId AND website_id = @websiteId AND rule_code = @ruleCode AND rule_code LIKE N'SD-%' AND status IN (0, 2)
            """, new { organizationId, websiteId, ruleCode, status }, ct);

    // ---- reads ----

    public async Task<StructuredDataSummaryRow> GetSummaryAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, CancellationToken ct = default)
    {
        var row = await _db.QuerySingleOrDefaultAsync<StructuredDataSummaryRow>(
            """
            SELECT
              (SELECT COUNT(*) FROM SEO_PageFacts pf JOIN crawl_pages p ON p.id = pf.crawl_page_id JOIN crawl_jobs j ON j.id = p.crawl_job_id
                 WHERE j.organization_id = @organizationId AND j.website_id = @websiteId AND p.crawl_job_id = @crawlJobId AND pf.extraction_status = 1) AS PagesAnalyzed,
              COUNT(DISTINCT sd.crawl_page_id) AS PagesWithStructuredData,
              COUNT(sd.id) AS TotalEntities,
              ISNULL(SUM(CASE WHEN sd.validation_status = 0 THEN 1 ELSE 0 END), 0) AS ValidEntities,
              ISNULL(SUM(CASE WHEN sd.validation_status = 3 THEN 1 ELSE 0 END), 0) AS InvalidEntities,
              ISNULL(SUM(CASE WHEN sd.validation_status = 2 THEN 1 ELSE 0 END), 0) AS WarningEntities,
              ISNULL(SUM(CASE WHEN sd.validation_status = 1 THEN 1 ELSE 0 END), 0) AS NotValidatedEntities
            FROM dbo.SEO_StructuredData sd
            WHERE sd.organization_id = @organizationId AND sd.website_id = @websiteId AND sd.crawl_job_id = @crawlJobId
            """, new { organizationId, websiteId, crawlJobId }, ct);
        return row ?? new StructuredDataSummaryRow();
    }

    public Task<IReadOnlyList<StructuredDataCountRow>> ListSchemaTypeCountsAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, CancellationToken ct = default) =>
        _db.QueryAsync<StructuredDataCountRow>(
            """
            SELECT ISNULL(schema_type, N'Unknown') AS [Key], COUNT(*) AS [Count]
            FROM dbo.SEO_StructuredData
            WHERE organization_id = @organizationId AND website_id = @websiteId AND crawl_job_id = @crawlJobId
            GROUP BY ISNULL(schema_type, N'Unknown')
            ORDER BY COUNT(*) DESC, ISNULL(schema_type, N'Unknown')
            """, new { organizationId, websiteId, crawlJobId }, ct);

    public Task<IReadOnlyList<StructuredDataCountRow>> ListSourceCountsAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, CancellationToken ct = default) =>
        _db.QueryAsync<StructuredDataCountRow>(
            """
            SELECT validation_source AS [Key], validator_version AS Extra, COUNT(*) AS [Count]
            FROM dbo.SEO_StructuredData
            WHERE organization_id = @organizationId AND website_id = @websiteId AND crawl_job_id = @crawlJobId
            GROUP BY validation_source, validator_version
            ORDER BY validation_source, validator_version
            """, new { organizationId, websiteId, crawlJobId }, ct);

    private const string PageFrom =
        """
        FROM dbo.SEO_StructuredData sd
        JOIN dbo.crawl_pages p ON p.id = sd.crawl_page_id
        WHERE sd.organization_id = @organizationId AND sd.website_id = @websiteId AND sd.crawl_job_id = @crawlJobId
          AND (@search IS NULL OR sd.page_url LIKE @search ESCAPE N'\')
        GROUP BY sd.crawl_page_id, sd.page_url, p.fetched_at
        HAVING (@schemaType IS NULL OR SUM(CASE WHEN sd.schema_type = @schemaType THEN 1 ELSE 0 END) > 0)
           AND (@parsing IS NULL OR MAX(sd.parsing_status) = @parsing)
           AND (@validation IS NULL OR MAX(sd.validation_status) = @validation)
        """;

    private static DynamicParameters PageParams(Guid organizationId, Guid websiteId, Guid crawlJobId, StructuredDataPageFilter f) =>
        new(new
        {
            organizationId, websiteId, crawlJobId, search = Like(f.Search), schemaType = AllToNull(f.SchemaType),
            parsing = StructuredDataValidation.Index(f.ParsingStatus, StructuredDataValidation.ParsingStatuses),
            validation = StructuredDataValidation.Index(f.ValidationStatus, StructuredDataValidation.ValidationStatuses)
        });

    public async Task<PagedResult<StructuredDataPageRow>> ListPagesAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, StructuredDataPageFilter filter, int offset, int take,
        CancellationToken ct = default)
    {
        var total = await _db.QuerySingleOrDefaultAsync<int>($"SELECT COUNT(*) FROM (SELECT sd.crawl_page_id {PageFrom}) x", PageParams(organizationId, websiteId, crawlJobId, filter), ct);
        var p = PageParams(organizationId, websiteId, crawlJobId, filter);
        p.Add("offset", offset);
        p.Add("take", take);
        var dir = filter.Descending ? "DESC" : "ASC";
        var key = filter.SortBy?.ToLowerInvariant() switch
        {
            "entitycount" => "COUNT(*)",
            "issuecount" => "SUM(sd.issue_count)",
            "lastcrawled" => "p.fetched_at",
            _ => "sd.page_url"
        };
        // Deterministic order: the tie-breaker (crawl_page_id) is never one of the sort keys, so no column repeats (SQL Server error 169).
        var order = $"{key} {dir}, sd.crawl_page_id";
        var rows = await _db.QueryAsync<StructuredDataPageRow>(
            $"""
             SELECT sd.crawl_page_id AS CrawlPageId, sd.page_url AS Url, COUNT(*) AS EntityCount,
                    STRING_AGG(ISNULL(sd.schema_type, N'Unknown'), N',') AS SchemaTypes,
                    MAX(sd.parsing_status) AS ParsingStatus, MAX(sd.validation_status) AS ValidationStatus, SUM(sd.issue_count) AS IssueCount, p.fetched_at AS LastCrawledAt
             {PageFrom}
             ORDER BY {order}
             OFFSET @offset ROWS FETCH NEXT @take ROWS ONLY
             """, p, ct);
        return new PagedResult<StructuredDataPageRow>(rows, offset / Math.Max(1, take) + 1, take, total);
    }

    private const string EntityColumns =
        """
        sd.id AS Id, sd.crawl_page_id AS CrawlPageId, sd.page_url AS PageUrl, sd.source_format AS SourceFormat, sd.schema_type AS SchemaType, sd.original_type AS OriginalType,
        sd.type_support AS TypeSupport, sd.entity_name AS EntityName, sd.entity_identifier AS EntityIdentifier, sd.raw_data AS RawData, sd.normalized_data AS NormalizedData,
        sd.parsing_status AS ParsingStatus, sd.validation_status AS ValidationStatus, sd.rich_result_status AS RichResultStatus, sd.validation_source AS ValidationSource,
        sd.validator_version AS ValidatorVersion, sd.parse_issues AS ParseIssues, sd.validation_errors AS ValidationErrors, sd.validation_warnings AS ValidationWarnings,
        sd.property_results AS PropertyResults, sd.issue_count AS IssueCount, sd.detected_at AS DetectedAt
        """;

    private const string EntityFrom =
        """
        FROM dbo.SEO_StructuredData sd
        WHERE sd.organization_id = @organizationId AND sd.website_id = @websiteId AND sd.crawl_job_id = @crawlJobId
          AND (@search IS NULL OR sd.page_url LIKE @search ESCAPE N'\' OR sd.entity_name LIKE @search ESCAPE N'\' OR sd.schema_type LIKE @search ESCAPE N'\')
          AND (@schemaType IS NULL OR sd.schema_type = @schemaType)
          AND (@format IS NULL OR sd.source_format = @format)
          AND (@parsing IS NULL OR sd.parsing_status = @parsing)
          AND (@validation IS NULL OR sd.validation_status = @validation)
        """;

    public async Task<PagedResult<StructuredDataEntityRow>> ListEntitiesAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, StructuredDataEntityFilter filter, int offset, int take,
        CancellationToken ct = default)
    {
        DynamicParameters Params() => new(new
        {
            organizationId, websiteId, crawlJobId, search = Like(filter.Search), schemaType = AllToNull(filter.SchemaType), format = FormatOrNull(filter.Format),
            parsing = StructuredDataValidation.Index(filter.ParsingStatus, StructuredDataValidation.ParsingStatuses),
            validation = StructuredDataValidation.Index(filter.ValidationStatus, StructuredDataValidation.ValidationStatuses)
        });

        var total = await _db.QuerySingleOrDefaultAsync<int>($"SELECT COUNT(*) {EntityFrom}", Params(), ct);
        var p = Params();
        p.Add("offset", offset);
        p.Add("take", take);
        var dir = filter.Descending ? "DESC" : "ASC";
        var key = filter.SortBy?.ToLowerInvariant() switch
        {
            "schematype" => "sd.schema_type",
            "detectedat" => "sd.detected_at",
            "validationstatus" => "sd.validation_status",
            _ => "sd.page_url"
        };
        var rows = await _db.QueryAsync<StructuredDataEntityRow>(
            $"SELECT {EntityColumns} {EntityFrom} ORDER BY {key} {dir}, sd.id OFFSET @offset ROWS FETCH NEXT @take ROWS ONLY", p, ct);
        return new PagedResult<StructuredDataEntityRow>(rows, offset / Math.Max(1, take) + 1, take, total);
    }

    public Task<StructuredDataEntityRow?> GetEntityAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, Guid entityId, CancellationToken ct = default) =>
        _db.QuerySingleOrDefaultAsync<StructuredDataEntityRow>(
            $"""
             SELECT {EntityColumns}
             FROM dbo.SEO_StructuredData sd
             WHERE sd.organization_id = @organizationId AND sd.website_id = @websiteId AND sd.crawl_job_id = @crawlJobId AND sd.id = @entityId
             """, new { organizationId, websiteId, crawlJobId, entityId }, ct);

    private static string? AllToNull(string? v) => string.IsNullOrWhiteSpace(v) || v.Equals("All", StringComparison.OrdinalIgnoreCase) ? null : v.Trim();

    private static string? FormatOrNull(string? v) =>
        StructuredDataValidation.Formats.FirstOrDefault(f => f.Equals(v?.Trim(), StringComparison.OrdinalIgnoreCase));

    private static string? Like(string? search) =>
        string.IsNullOrWhiteSpace(search)
            ? null
            : "%" + search.Trim().Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_").Replace("[", "\\[") + "%";
}

using System.Text.Json;
using Microsoft.Extensions.Logging;
using SpocOrbit.Platform.Application.Configuration;
using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.Crawl;
using SpocOrbit.Platform.Application.Models.Keywords;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Application.Ports.Out;
using SpocOrbit.Platform.Application.Seo.Cannibalization;
using SpocOrbit.Platform.Application.Seo.Content;
using SpocOrbit.Platform.Domain.Abstractions;
using SpocOrbit.Platform.Domain.Enum;
using SpocOrbit.Platform.Domain.Exceptions;

namespace SpocOrbit.Platform.Application.Services;

/// <summary>
/// BE-ON-010.3-.6: cannibalization analysis and candidate lifecycle. Every call first proves the website (and audit) belong to the organization (404
/// otherwise). Analysis is queued per audit run (idempotent, leased, retried), computed fully in memory from the audit's stored page facts and the
/// active mappings, and only then persisted, so a failed run never overwrites earlier results. Results are potential candidates: advisory, explained by
/// evidence, and nothing on the website is ever changed.
/// </summary>
public sealed class CannibalizationService : ICannibalizationService
{
    public const string FixRuleCode = "KEYWORD-CANNIBALIZATION";
    private const int MaxNotesLength = 1000;
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private readonly ICannibalizationRepository _repo;
    private readonly IKeywordMappingRepository _mappings;
    private readonly IContentAnalysisRepository _content;
    private readonly ICrawlRunRepository _runs;
    private readonly IWebsiteRepository _websites;
    private readonly IFixCenterService _fixCenter;
    private readonly IKeywordMetricsProvider _metrics;
    private readonly CannibalizationOptions _options;
    private readonly IClock _clock;
    private readonly ILogger<CannibalizationService> _logger;

    public CannibalizationService(ICannibalizationRepository repo, IKeywordMappingRepository mappings, IContentAnalysisRepository content,
        ICrawlRunRepository runs, IWebsiteRepository websites, IFixCenterService fixCenter, IKeywordMetricsProvider metrics,
        CannibalizationOptions options, IClock clock, ILogger<CannibalizationService> logger)
    {
        _repo = repo;
        _mappings = mappings;
        _content = content;
        _runs = runs;
        _websites = websites;
        _fixCenter = fixCenter;
        _metrics = metrics;
        _options = options;
        _clock = clock;
        _logger = logger;
    }

    public async Task<CannibalizationRunResultDto> RunAsync(Guid organizationId, Guid userId, Guid websiteId, Guid auditId, CancellationToken ct = default)
    {
        var job = await EnsureAuditAsync(organizationId, websiteId, auditId, ct);
        if ((CrawlJobStatus)job.Status != CrawlJobStatus.Completed)
        {
            throw new ConflictException("Cannibalization analysis can only run for a completed audit.");
        }

        var (id, created) = await _repo.TryEnqueueAsync(organizationId, websiteId, auditId, userId, _clock.UtcNow, ct);
        if (created)
        {
            _logger.LogInformation("Cannibalization analysis {RunId} queued for crawl job {CrawlJobId}", id, auditId);
            return new CannibalizationRunResultDto(websiteId, auditId, id, "Pending", "Cannibalization analysis queued.", false);
        }

        var active = await _repo.GetActiveRunAsync(organizationId, websiteId, auditId, ct);
        return new CannibalizationRunResultDto(websiteId, auditId, id, active?.Status ?? "Pending", "An analysis of this audit is already queued or running.", true);
    }

    public async Task<int> ProcessPendingAsync(TimeSpan lease, CancellationToken ct = default)
    {
        var now = _clock.UtcNow;
        var item = await _repo.ClaimNextAsync(now, now - lease, ct);
        if (item is null) return 0;

        try
        {
            var found = await ExecuteAsync(item, ct);
            await _repo.CompleteAsync(item.Id, found, _clock.UtcNow, ct);
            _logger.LogInformation("Cannibalization analysis {RunId} completed with {Candidates} candidates", item.Id, found);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw; // the run stays Running; the lease lets it be claimed again
        }
        catch (ConflictException ex)
        {
            // Permanent: re-trying the same input cannot succeed.
            _logger.LogWarning("Cannibalization analysis {RunId} failed permanently: {Reason}", item.Id, ex.Message);
            await _repo.FailAsync(item.Id, "ANALYSIS_REJECTED", _clock.UtcNow, CancellationToken.None);
        }
        catch (Exception ex)
        {
            if (item.AttemptCount < _options.MaxAttempts)
            {
                _logger.LogWarning(ex, "Cannibalization analysis {RunId} failed (attempt {Attempt}); it will be retried", item.Id, item.AttemptCount);
                await _repo.RequeueAsync(item.Id, "TRANSIENT_ERROR", CancellationToken.None);
            }
            else
            {
                _logger.LogError(ex, "Cannibalization analysis {RunId} failed after {Attempts} attempts", item.Id, item.AttemptCount);
                await _repo.FailAsync(item.Id, "ANALYSIS_FAILED", _clock.UtcNow, CancellationToken.None);
            }
        }

        return 1;
    }

    /// <summary>Computes everything first; persistence starts only after the full result exists.</summary>
    private async Task<int> ExecuteAsync(CannibalizationWorkItem item, CancellationToken ct)
    {
        var mappings = await _mappings.ListActiveAsync(item.OrganizationId, item.WebsiteId, _options.MaxMappings + 1, ct);
        if (mappings.Count > _options.MaxMappings)
        {
            throw new ConflictException($"The website has more than {_options.MaxMappings} active keyword mappings.");
        }

        var pageRows = await _content.LoadPagesAsync(item.OrganizationId, item.WebsiteId, item.CrawlJobId, _options.MaxPages, true, ct);
        var pages = new Dictionary<string, PageSignals>(StringComparer.Ordinal);
        foreach (var row in pageRows)
        {
            var page = ContentPageFactory.Build(row);
            var signals = new PageSignals(
                row.Url, page.Title, page.Headings.FirstOrDefault(h => h.Level == 1)?.Text, page.Headings.Select(h => h.Text).ToList(), page.PageType,
                row.WordCount ?? page.WordCount, row.CanonicalUrl, page.MainText);
            pages.TryAdd(KeywordUrl.Key(row.Url), signals);
            if (!string.IsNullOrWhiteSpace(row.FinalUrl)) pages.TryAdd(KeywordUrl.Key(row.FinalUrl), signals);
        }

        var metrics = await LoadMetricsAsync(item.OrganizationId, item.WebsiteId, mappings.Select(m => m.Keyword).Distinct(StringComparer.OrdinalIgnoreCase).ToList(), ct);
        var inputs = mappings.Select(m => new MappingInput(m.Id, m.KeywordId, m.Keyword, m.PageUrl, m.MappingType, m.SearchIntent)).ToList();
        var detected = CannibalizationEngine.Detect(inputs, pages, metrics, _options);

        var upserts = detected.Select(d => new CandidateUpsert(
            d.KeywordId, d.Fingerprint, d.Impact.ToString(), d.Intent?.ToString(), d.Similarity.HasValue ? (decimal)d.Similarity.Value : null, d.PageCount,
            d.Reason, d.RecommendedAction, JsonSerializer.Serialize(d.Evidence, Json))).ToList();

        var now = _clock.UtcNow;
        await _repo.UpsertCandidatesAsync(item.OrganizationId, item.WebsiteId, item.CrawlJobId, upserts, now, ct);
        await _repo.ResolveMissingAsync(item.OrganizationId, item.WebsiteId, upserts.Select(u => u.Fingerprint).ToList(), now, ct);
        return upserts.Count;
    }

    public async Task<PagedResult<CannibalizationCandidateDto>> ListAsync(Guid organizationId, Guid websiteId, CannibalizationFilter filter, int page,
        int pageSize, CancellationToken ct = default)
    {
        await EnsureWebsiteAsync(organizationId, websiteId, ct);
        var req = new PageRequest { Page = page, PageSize = pageSize };
        var normalized = filter with
        {
            Search = string.IsNullOrWhiteSpace(filter.Search) ? null : filter.Search.Trim(),
            Status = StatusFilter(filter.Status),
            Intent = AllToNull(filter.Intent) is { } i ? ParseEnum<SearchIntent>(i, "intent").ToString() : null,
            Impact = AllToNull(filter.Impact) is { } m ? ParseEnum<CannibalizationImpact>(m, "impact").ToString() : null
        };

        var (rows, total) = await _repo.ListAsync(organizationId, websiteId, normalized, req.Offset, req.PageSize, ct);
        return new PagedResult<CannibalizationCandidateDto>(rows.Select(r => ToDto(r, ParseEvidence(r))).ToList(), req.Page, req.PageSize, total);
    }

    public async Task<CannibalizationDetailDto> GetAsync(Guid organizationId, Guid websiteId, Guid candidateId, CancellationToken ct = default)
    {
        var row = await LoadAsync(organizationId, websiteId, candidateId, ct);
        var evidence = ParseEvidence(row);
        var history = await _repo.ListHistoryAsync(organizationId, websiteId, candidateId, ct);
        return new CannibalizationDetailDto(ToDto(row, evidence), evidence,
            history.Select(h => new CannibalizationHistoryDto(h.Action, h.PreviousStatus, h.NewStatus, h.Note, h.ChangedBy, h.ChangedAt)).ToList());
    }

    public async Task<CannibalizationEvidenceDto> GetEvidenceAsync(Guid organizationId, Guid websiteId, Guid candidateId, CancellationToken ct = default) =>
        ParseEvidence(await LoadAsync(organizationId, websiteId, candidateId, ct));

    public async Task<CannibalizationStatusUpdateDto> UpdateStatusAsync(Guid organizationId, Guid userId, Guid websiteId, Guid candidateId, string? status,
        string? notes, CancellationToken ct = default)
    {
        var row = await LoadAsync(organizationId, websiteId, candidateId, ct);
        if (string.IsNullOrWhiteSpace(status) && notes is null) throw Invalid("status", "Provide a status and/or review notes.");
        if (notes is { Length: > MaxNotesLength }) throw Invalid("notes", $"Notes can be at most {MaxNotesLength} characters.");

        var current = Enum.Parse<CannibalizationStatus>(row.Status);
        var target = current;
        if (!string.IsNullOrWhiteSpace(status))
        {
            target = ParseEnum<CannibalizationStatus>(status, "status");
            if (target != current && !CannibalizationTransitions.IsAllowed(current, target))
            {
                throw new ConflictException($"A candidate cannot move from {current} to {target}.");
            }
        }

        if (target == current && notes is null) return new CannibalizationStatusUpdateDto(candidateId, current.ToString(), row.ReviewNotes); // idempotent

        var action = target != current ? "StatusChanged" : "NotesUpdated";
        await _repo.UpdateReviewAsync(organizationId, websiteId, candidateId, target.ToString(), notes, action, current.ToString(), userId, _clock.UtcNow, ct);
        _logger.LogInformation("Cannibalization candidate {CandidateId} {Action}: {From} -> {To}", candidateId, action, current, target);
        return new CannibalizationStatusUpdateDto(candidateId, target.ToString(), notes ?? row.ReviewNotes);
    }

    public async Task<CannibalizationFixTaskDto> CreateFixTaskAsync(Guid organizationId, Guid userId, Guid websiteId, Guid candidateId, string? note,
        Guid? assigneeUserId, CancellationToken ct = default)
    {
        var row = await LoadAsync(organizationId, websiteId, candidateId, ct);
        if (row.FindingId is { } existing) return new CannibalizationFixTaskDto(candidateId, existing, false); // idempotent

        if (row.Status is nameof(CannibalizationStatus.Dismissed) or nameof(CannibalizationStatus.Resolved))
        {
            throw new ConflictException("A fix task can only be created for a candidate that is still open for review.");
        }

        var evidence = ParseEvidence(row);
        var url = evidence.Pages.FirstOrDefault()?.Url ?? string.Empty;
        var severity = row.ImpactLevel == nameof(CannibalizationImpact.Low) ? 0 : 1; // Info / Warning; a candidate is never an Error
        var findingId = await _repo.UpsertFindingAsync(organizationId, websiteId, row.CrawlJobId, FixRuleCode, "1.0", (int)SeoCategory.Content, severity, url,
            row.DetectionReason, $"Potential keyword cannibalization for \"{row.Keyword}\": {row.RecommendedAction}", row.Fingerprint, ct);

        await _fixCenter.UpsertReviewMarkAsync(organizationId, userId, ProblemSource.Seo, findingId, note, assigneeUserId, null, ct);
        await _repo.SetFindingAsync(organizationId, websiteId, candidateId, findingId, userId, _clock.UtcNow, ct);
        return new CannibalizationFixTaskDto(candidateId, findingId, true);
    }

    // ---- helpers ----

    private async Task<CannibalizationRow> LoadAsync(Guid organizationId, Guid websiteId, Guid candidateId, CancellationToken ct)
    {
        await EnsureWebsiteAsync(organizationId, websiteId, ct);
        return await _repo.GetAsync(organizationId, websiteId, candidateId, ct) ?? throw new NotFoundException("Candidate", candidateId);
    }

    private static CannibalizationEvidenceDto ParseEvidence(CannibalizationRow row)
    {
        try
        {
            return JsonSerializer.Deserialize<CannibalizationEvidenceDto>(row.EvidenceJson, Json) ?? Empty(row.Keyword);
        }
        catch (JsonException)
        {
            return Empty(row.Keyword);
        }
    }

    private static CannibalizationEvidenceDto Empty(string keyword) =>
        new(keyword, Array.Empty<EvidenceSignalDto>(), Array.Empty<EvidencePageDto>(), Array.Empty<EvidencePairDto>(), Array.Empty<RecommendationDto>(),
            CannibalizationEngine.Limitations);

    private static CannibalizationCandidateDto ToDto(CannibalizationRow r, CannibalizationEvidenceDto ev) => new(
        r.Id, r.WebsiteId, r.CrawlJobId, r.KeywordId, r.Keyword,
        ev.Pages.Select(p => new CompetingPageDto(p.Url, p.MappingType, p.Intent)).ToList(),
        ev.Pages.Select(p => p.MappingType).Distinct().ToList(),
        ev.Pages.Select(p => p.Intent).Where(i => i is not null).Select(i => i!).Distinct().ToList(),
        r.SearchIntent, r.SimilarityScore.HasValue ? (double)r.SimilarityScore.Value : null, r.ImpactLevel, r.Status, r.DetectionReason, r.RecommendedAction,
        r.ReviewNotes, r.ReviewedBy, r.ReviewedAt, r.FindingId.HasValue, r.FirstDetectedAt, r.LastDetectedAt, "Potential candidate",
        CannibalizationEngine.Limitations);

    private async Task<IReadOnlyDictionary<string, KeywordMetricsDto>> LoadMetricsAsync(Guid organizationId, Guid websiteId,
        IReadOnlyCollection<string> keywords, CancellationToken ct)
    {
        var empty = new Dictionary<string, KeywordMetricsDto>(StringComparer.OrdinalIgnoreCase);
        if (keywords.Count == 0) return empty;
        try
        {
            return new Dictionary<string, KeywordMetricsDto>(await _metrics.GetMetricsAsync(organizationId, websiteId, keywords, ct), StringComparer.OrdinalIgnoreCase);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            // Rank data is optional: analysis continues on mapping and content signals only.
            _logger.LogWarning(ex, "Keyword metrics provider unavailable for website {WebsiteId}; analyzing without rank data", websiteId);
            return empty;
        }
    }

    /// <summary>Null (default) lists detected candidates (not Resolved); "All" lists every status; otherwise one status.</summary>
    private static string? StatusFilter(string? status)
    {
        if (string.IsNullOrWhiteSpace(status)) return null;
        if (status.Equals("All", StringComparison.OrdinalIgnoreCase)) return "All";
        return ParseEnum<CannibalizationStatus>(status, "status").ToString();
    }

    private static string? AllToNull(string? value) =>
        string.IsNullOrWhiteSpace(value) || value.Equals("All", StringComparison.OrdinalIgnoreCase) ? null : value;

    private async Task EnsureWebsiteAsync(Guid organizationId, Guid websiteId, CancellationToken ct) =>
        _ = await _websites.GetAsync(organizationId, websiteId, ct) ?? throw new NotFoundException("Website", websiteId);

    private async Task<CrawlJobRow> EnsureAuditAsync(Guid organizationId, Guid websiteId, Guid auditId, CancellationToken ct)
    {
        await EnsureWebsiteAsync(organizationId, websiteId, ct);
        var job = await _runs.GetDetailAsync(organizationId, auditId, ct);
        if (job is null || job.WebsiteId != websiteId) throw new NotFoundException("Audit", auditId);
        return job;
    }

    private static T ParseEnum<T>(string value, string field) where T : struct, Enum =>
        Enum.TryParse<T>(value, true, out var parsed) && Enum.IsDefined(parsed)
            ? parsed
            : throw Invalid(field, $"{field} must be one of: {string.Join(", ", Enum.GetNames<T>())}.");

    private static ValidationException Invalid(string field, string message) =>
        new(new Dictionary<string, string[]> { [field] = new[] { message } });
}

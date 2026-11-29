using System.Text.RegularExpressions;
using Microsoft.Extensions.Logging;
using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.Keywords;
using SpocOrbit.Platform.Application.Models.Websites;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Application.Ports.Out;
using SpocOrbit.Platform.Application.Seo.Cannibalization;
using SpocOrbit.Platform.Domain.Abstractions;
using SpocOrbit.Platform.Domain.Constants;
using SpocOrbit.Platform.Domain.Enum;
using SpocOrbit.Platform.Domain.Exceptions;

namespace SpocOrbit.Platform.Application.Services;

/// <summary>
/// BE-ON-010.1/.2/.7: keyword mapping management. Every call first proves the website belongs to the organization (404 otherwise); the tenant id is
/// supplied by the caller (JWT), never by the request. Keywords are reused from the organization's shared library, a page has at most one active primary
/// keyword and never the same keyword twice, and every change is audited together with the mapping. Metrics are read from the authorized provider only
/// and are reported as unavailable (never estimated) when it has nothing.
/// </summary>
public sealed partial class KeywordMappingService : IKeywordMappingService
{
    private const int MaxKeywordLength = 200;
    private const int SearchResults = 20;

    private readonly IKeywordMappingRepository _repo;
    private readonly ICannibalizationRepository _candidates;
    private readonly ICrawlRunRepository _runs;
    private readonly IWebsiteRepository _websites;
    private readonly IKeywordMetricsProvider _metrics;
    private readonly IClock _clock;
    private readonly ILogger<KeywordMappingService> _logger;
    private readonly IOnPageUsageMeter? _usage;

    /// <param name="usage">GAP-14: On-Page usage meter enforcing the <c>onpage_keyword_mappings</c> plan limit (always registered in DI).</param>
    public KeywordMappingService(IKeywordMappingRepository repo, ICannibalizationRepository candidates, ICrawlRunRepository runs,
        IWebsiteRepository websites, IKeywordMetricsProvider metrics, IClock clock, ILogger<KeywordMappingService> logger,
        IOnPageUsageMeter? usage = null)
    {
        _usage = usage;
        _repo = repo;
        _candidates = candidates;
        _runs = runs;
        _websites = websites;
        _metrics = metrics;
        _clock = clock;
        _logger = logger;
    }

    public async Task<KeywordPageMappingDto> CreateAsync(Guid organizationId, Guid userId, Guid websiteId, string pageUrl, string keyword,
        string mappingType, string? source, string? searchIntent, CancellationToken ct = default)
    {
        var website = await EnsureWebsiteAsync(organizationId, websiteId, ct);
        var url = KeywordUrl.Normalize(pageUrl, website.Url)
                  ?? throw Invalid("pageUrl", "Page URL must be an http(s) URL on the website's domain.");
        var text = NormalizeKeyword(keyword);
        var type = ParseEnum<KeywordMappingType>(mappingType, "mappingType");
        var src = string.IsNullOrWhiteSpace(source) ? KeywordMappingSource.Manual : ParseEnum<KeywordMappingSource>(source, "source");
        var intent = ParseOptionalIntent(searchIntent);

        if (type == KeywordMappingType.Primary && await _repo.GetActivePrimaryAsync(organizationId, websiteId, url, ct) is { } existing)
        {
            throw new ConflictException($"This page already has an active primary keyword (\"{existing.Keyword}\"). Change or archive it first.");
        }

        // GAP-14: active mappings are a live count against the plan (archiving frees a slot), so nothing is recorded after the insert.
        if (_usage is not null)
        {
            await _usage.EnsureAsync(organizationId, FeatureCodes.OnPageKeywordMappings, 1, ct);
        }

        var now = _clock.UtcNow;
        var keywordId = await _repo.GetOrCreateKeywordAsync(organizationId, text, now, ct);
        if (await _repo.ActiveMappingExistsAsync(organizationId, websiteId, url, keywordId, null, ct))
        {
            throw new ConflictException("This keyword is already mapped to the page.");
        }

        var row = new KeywordMappingRow
        {
            Id = Guid.NewGuid(), OrganizationId = organizationId, WebsiteId = websiteId, KeywordId = keywordId, Keyword = text, PageUrl = url,
            MappingType = type.ToString(), Status = nameof(KeywordMappingStatus.Active), Source = src.ToString(), SearchIntent = intent?.ToString(),
            CreatedBy = userId, UpdatedBy = userId, CreatedAt = now, UpdatedAt = now
        };
        await _repo.AddAsync(row, ct);
        _logger.LogInformation("Keyword mapping {MappingId} created for website {WebsiteId}", row.Id, websiteId);

        return await BuildPageAsync(organizationId, websiteId, url, KeywordMappingStatus.Active.ToString(), ct);
    }

    public async Task<KeywordPageMappingDto> UpdateAsync(Guid organizationId, Guid userId, Guid websiteId, Guid mappingId, string? keyword,
        string? mappingType, string? searchIntent, CancellationToken ct = default)
    {
        await EnsureWebsiteAsync(organizationId, websiteId, ct);
        var row = await _repo.GetAsync(organizationId, websiteId, mappingId, ct) ?? throw new NotFoundException("Mapping", mappingId);
        if (row.Status == nameof(KeywordMappingStatus.Archived)) throw new ConflictException("An archived mapping cannot be changed.");

        var previousKeyword = row.Keyword;
        var previousType = row.MappingType;
        var changed = false;

        var newType = string.IsNullOrWhiteSpace(mappingType) ? row.MappingType : ParseEnum<KeywordMappingType>(mappingType, "mappingType").ToString();
        var newKeywordId = row.KeywordId;
        var newText = row.Keyword;
        if (!string.IsNullOrWhiteSpace(keyword))
        {
            newText = NormalizeKeyword(keyword);
            if (!string.Equals(newText, row.Keyword, StringComparison.OrdinalIgnoreCase))
            {
                newKeywordId = await _repo.GetOrCreateKeywordAsync(organizationId, newText, _clock.UtcNow, ct);
            }
            else
            {
                newText = row.Keyword;
            }
        }

        if (newType == nameof(KeywordMappingType.Primary) && newType != row.MappingType
            && await _repo.GetActivePrimaryAsync(organizationId, websiteId, row.PageUrl, ct) is { } other && other.Id != row.Id)
        {
            throw new ConflictException($"This page already has an active primary keyword (\"{other.Keyword}\"). Change or archive it first.");
        }
        if (newKeywordId != row.KeywordId && await _repo.ActiveMappingExistsAsync(organizationId, websiteId, row.PageUrl, newKeywordId, row.Id, ct))
        {
            throw new ConflictException("This keyword is already mapped to the page.");
        }

        if (newKeywordId != row.KeywordId) { row.KeywordId = newKeywordId; row.Keyword = newText; changed = true; }
        if (newType != row.MappingType) { row.MappingType = newType; changed = true; }
        if (searchIntent is not null)
        {
            var intent = ParseOptionalIntent(searchIntent)?.ToString();
            if (intent != row.SearchIntent) { row.SearchIntent = intent; changed = true; }
        }

        if (changed)
        {
            var now = _clock.UtcNow;
            row.UpdatedAt = now;
            row.UpdatedBy = userId;
            await _repo.UpdateAsync(row, "Updated", previousKeyword, previousType, now, ct);
            _logger.LogInformation("Keyword mapping {MappingId} updated for website {WebsiteId}", row.Id, websiteId);
        }

        return await BuildPageAsync(organizationId, websiteId, row.PageUrl, KeywordMappingStatus.Active.ToString(), ct);
    }

    public async Task ArchiveAsync(Guid organizationId, Guid userId, Guid websiteId, Guid mappingId, CancellationToken ct = default)
    {
        await EnsureWebsiteAsync(organizationId, websiteId, ct);
        var row = await _repo.GetAsync(organizationId, websiteId, mappingId, ct) ?? throw new NotFoundException("Mapping", mappingId);
        if (row.Status == nameof(KeywordMappingStatus.Archived)) return; // idempotent

        var now = _clock.UtcNow;
        row.Status = nameof(KeywordMappingStatus.Archived);
        row.UpdatedAt = now;
        row.UpdatedBy = userId;
        await _repo.UpdateAsync(row, "Archived", row.Keyword, row.MappingType, now, ct);
        _logger.LogInformation("Keyword mapping {MappingId} archived for website {WebsiteId}", row.Id, websiteId);
    }

    public async Task<KeywordPageMappingDto> GetAsync(Guid organizationId, Guid websiteId, Guid mappingId, CancellationToken ct = default)
    {
        await EnsureWebsiteAsync(organizationId, websiteId, ct);
        var row = await _repo.GetAsync(organizationId, websiteId, mappingId, ct) ?? throw new NotFoundException("Mapping", mappingId);
        return await BuildPageAsync(organizationId, websiteId, row.PageUrl, null, ct);
    }

    public async Task<PagedResult<KeywordPageMappingDto>> ListAsync(Guid organizationId, Guid websiteId, KeywordMappingFilter filter, int page,
        int pageSize, CancellationToken ct = default)
    {
        await EnsureWebsiteAsync(organizationId, websiteId, ct);
        var req = new PageRequest { Page = page, PageSize = pageSize };
        var normalized = new KeywordMappingFilter(
            string.IsNullOrWhiteSpace(filter.Search) ? null : filter.Search.Trim(),
            NormalizeStatusFilter(filter.Status),
            IsAll(filter.Intent) ? null : ParseEnum<SearchIntent>(filter.Intent!, "intent").ToString());

        var (pages, total) = await _repo.ListPagesAsync(organizationId, websiteId, normalized, req.Offset, req.PageSize, ct);
        if (pages.Count == 0) return new PagedResult<KeywordPageMappingDto>(Array.Empty<KeywordPageMappingDto>(), req.Page, req.PageSize, total);

        var rows = await _repo.ListByPagesAsync(organizationId, websiteId, pages.Select(p => KeywordUrl.Key(p.PageUrl)).ToList(), normalized.Status, ct);
        var metrics = await LoadMetricsAsync(organizationId, websiteId, rows.Select(r => r.Keyword).Distinct(StringComparer.OrdinalIgnoreCase).ToList(), ct);
        var byPage = rows.GroupBy(r => KeywordUrl.Key(r.PageUrl)).ToDictionary(g => g.Key, g => g.ToList());

        var items = pages
            .Where(p => byPage.ContainsKey(KeywordUrl.Key(p.PageUrl)))
            .Select(p => ToPageDto(websiteId, p.PageUrl, byPage[KeywordUrl.Key(p.PageUrl)], metrics))
            .ToList();
        return new PagedResult<KeywordPageMappingDto>(items, req.Page, req.PageSize, total);
    }

    public async Task<IReadOnlyList<KeywordSuggestionDto>> SearchKeywordsAsync(Guid organizationId, Guid websiteId, string term, CancellationToken ct = default)
    {
        await EnsureWebsiteAsync(organizationId, websiteId, ct);
        var rows = await _repo.SearchKeywordsAsync(organizationId, websiteId, term.Trim(), SearchResults, ct);
        return rows.Select(r => new KeywordSuggestionDto(r.KeywordId, r.Keyword, r.MappedPages)).ToList();
    }

    public async Task<PagedResult<KeywordMappingHistoryDto>> ListHistoryAsync(Guid organizationId, Guid websiteId, string? pageUrl, int page,
        int pageSize, CancellationToken ct = default)
    {
        var website = await EnsureWebsiteAsync(organizationId, websiteId, ct);
        var req = new PageRequest { Page = page, PageSize = pageSize };
        string? key = null;
        if (!string.IsNullOrWhiteSpace(pageUrl))
        {
            key = KeywordUrl.Key(KeywordUrl.Normalize(pageUrl, website.Url)
                                 ?? throw Invalid("pageUrl", "Page URL must be an http(s) URL on the website's domain."));
        }

        var (items, total) = await _repo.ListHistoryAsync(organizationId, websiteId, key, req.Offset, req.PageSize, ct);
        var dtos = items.Select(h => new KeywordMappingHistoryDto(h.Id, h.MappingId, h.WebsiteId, h.PageUrl, h.Action, h.PreviousKeyword, h.NewKeyword,
            h.PreviousMappingType, h.NewMappingType, h.ChangedBy, h.ChangedAt)).ToList();
        return new PagedResult<KeywordMappingHistoryDto>(dtos, req.Page, req.PageSize, total);
    }

    public async Task<KeywordMappingSummaryDto> GetSummaryAsync(Guid organizationId, Guid websiteId, Guid? auditId, CancellationToken ct = default)
    {
        await EnsureWebsiteAsync(organizationId, websiteId, ct);

        Guid? audit = null;
        if (auditId.HasValue)
        {
            var job = await _runs.GetDetailAsync(organizationId, auditId.Value, ct);
            if (job is null || job.WebsiteId != websiteId) throw new NotFoundException("Audit", auditId.Value);
            audit = job.Id;
        }
        else
        {
            var (jobs, _) = await _runs.ListPagedAsync(organizationId, websiteId, 1, 20, ct);
            audit = jobs.FirstOrDefault(j => j.Status == (int)CrawlJobStatus.Completed)?.Id;
        }

        var counts = await _repo.GetCountsAsync(organizationId, websiteId, ct);
        var analyzed = audit.HasValue ? await _repo.CountAnalyzedPagesAsync(organizationId, websiteId, audit.Value, ct) : 0;
        var byIntentRows = await _candidates.CountByIntentAsync(organizationId, websiteId, ct);
        var byIntent = byIntentRows.GroupBy(r => r.SearchIntent ?? "Unclassified").ToDictionary(g => g.Key, g => g.Sum(r => r.Count));
        var candidateTotal = byIntent.Values.Sum();

        var sample = await _repo.SearchKeywordsAsync(organizationId, websiteId, string.Empty, 50, ct);
        var metrics = await LoadMetricsAsync(organizationId, websiteId, sample.Select(s => s.Keyword).ToList(), ct);

        var insights = new List<KeywordInsightDto>();
        if (counts.PagesMapped == 0) insights.Add(new KeywordInsightDto("Info", "No pages have target keyword mappings yet."));
        else insights.Add(new KeywordInsightDto("Success", $"{counts.PagesMapped} pages have target keyword mappings."));
        if (candidateTotal > 0)
        {
            insights.Add(new KeywordInsightDto("Warning",
                $"{candidateTotal} keyword cannibalization candidates detected (multiple pages targeting the same keyword). They are candidates for review, not confirmed problems."));
        }
        if (byIntent.TryGetValue(nameof(SearchIntent.Informational), out var informational) && informational > 0)
        {
            insights.Add(new KeywordInsightDto("Info", $"{informational} candidates are informational intent."));
        }

        return new KeywordMappingSummaryDto(
            websiteId, audit, analyzed, counts.PagesMapped, counts.TotalKeywords, counts.PrimaryKeywords, counts.SecondaryKeywords, candidateTotal,
            new Dictionary<string, int> { ["Mapped"] = counts.PagesMapped, ["NotMapped"] = Math.Max(0, analyzed - counts.PagesMapped) },
            byIntent, insights, metrics.Values.Any(m => m.Available),
            "Pages Analyzed comes from the selected audit; mapping and candidate counts cover the whole website and match the default lists. Candidates are heuristic results for review.");
    }

    // ---- helpers ----

    private async Task<KeywordPageMappingDto> BuildPageAsync(Guid organizationId, Guid websiteId, string pageUrl, string? status, CancellationToken ct)
    {
        var rows = await _repo.ListByPagesAsync(organizationId, websiteId, new[] { KeywordUrl.Key(pageUrl) }, status, ct);
        var metrics = await LoadMetricsAsync(organizationId, websiteId, rows.Select(r => r.Keyword).Distinct(StringComparer.OrdinalIgnoreCase).ToList(), ct);
        return ToPageDto(websiteId, pageUrl, rows.ToList(), metrics);
    }

    private static KeywordPageMappingDto ToPageDto(Guid websiteId, string pageUrl, List<KeywordMappingRow> rows,
        IReadOnlyDictionary<string, KeywordMetricsDto> metrics)
    {
        KeywordRefDto Ref(KeywordMappingRow r) => new(r.Id, r.KeywordId, r.Keyword, r.MappingType, r.Status, r.Source, r.SearchIntent,
            metrics.TryGetValue(r.Keyword, out var m) ? m : KeywordMetricsDto.Unavailable);

        var primaryRow = rows.Where(r => r.MappingType == nameof(KeywordMappingType.Primary))
            .OrderBy(r => r.Status == nameof(KeywordMappingStatus.Active) ? 0 : 1).ThenBy(r => r.CreatedAt).FirstOrDefault();
        var others = rows.Where(r => r != primaryRow).OrderBy(r => r.Keyword, StringComparer.OrdinalIgnoreCase).ThenBy(r => r.Id).Select(Ref).ToList();
        var anyActive = rows.Any(r => r.Status == nameof(KeywordMappingStatus.Active));

        return new KeywordPageMappingDto(
            primaryRow?.Id ?? others.FirstOrDefault()?.MappingId,
            websiteId,
            rows.Count > 0 ? rows[0].PageUrl : pageUrl,
            primaryRow is null ? null : Ref(primaryRow),
            others,
            primaryRow?.SearchIntent ?? rows.Select(r => r.SearchIntent).FirstOrDefault(i => i is not null),
            anyActive ? nameof(KeywordMappingStatus.Active) : nameof(KeywordMappingStatus.Archived),
            rows.Count > 0 ? rows.Min(r => r.CreatedAt) : default,
            rows.Count > 0 ? rows.Max(r => r.UpdatedAt) : default);
    }

    /// <summary>Provider metrics keyed case-insensitively. A provider failure degrades to "unavailable"; it never fails the request.</summary>
    private async Task<IReadOnlyDictionary<string, KeywordMetricsDto>> LoadMetricsAsync(Guid organizationId, Guid websiteId,
        IReadOnlyCollection<string> keywords, CancellationToken ct)
    {
        var empty = new Dictionary<string, KeywordMetricsDto>(StringComparer.OrdinalIgnoreCase);
        if (keywords.Count == 0) return empty;
        try
        {
            var result = await _metrics.GetMetricsAsync(organizationId, websiteId, keywords, ct);
            return new Dictionary<string, KeywordMetricsDto>(result, StringComparer.OrdinalIgnoreCase);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Keyword metrics provider unavailable for website {WebsiteId}; metrics reported as unavailable", websiteId);
            return empty;
        }
    }

    private async Task<WebsiteRow> EnsureWebsiteAsync(Guid organizationId, Guid websiteId, CancellationToken ct) =>
        await _websites.GetAsync(organizationId, websiteId, ct) ?? throw new NotFoundException("Website", websiteId);

    private static string NormalizeKeyword(string? keyword)
    {
        var text = WhitespaceRegex().Replace(keyword ?? string.Empty, " ").Trim();
        if (text.Length is 0 or > MaxKeywordLength) throw Invalid("keyword", $"Keyword must be 1-{MaxKeywordLength} characters.");
        return text;
    }

    private static string? NormalizeStatusFilter(string? status)
    {
        if (string.IsNullOrWhiteSpace(status)) return nameof(KeywordMappingStatus.Active);
        if (IsAll(status)) return null;
        return ParseEnum<KeywordMappingStatus>(status, "status").ToString();
    }

    private static bool IsAll(string? value) => string.IsNullOrWhiteSpace(value) || value.Equals("All", StringComparison.OrdinalIgnoreCase);

    private static SearchIntent? ParseOptionalIntent(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : ParseEnum<SearchIntent>(value, "searchIntent");

    private static T ParseEnum<T>(string value, string field) where T : struct, Enum =>
        Enum.TryParse<T>(value, true, out var parsed) && Enum.IsDefined(parsed)
            ? parsed
            : throw Invalid(field, $"{field} must be one of: {string.Join(", ", Enum.GetNames<T>())}.");

    private static ValidationException Invalid(string field, string message) =>
        new(new Dictionary<string, string[]> { [field] = new[] { message } });

    [GeneratedRegex(@"\s+")]
    private static partial Regex WhitespaceRegex();
}

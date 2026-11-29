using System.Globalization;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using SpocOrbit.Platform.Application.AuditHistory;
using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.AuditHistory;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Application.Ports.Out;
using SpocOrbit.Platform.Domain.Abstractions;
using SpocOrbit.Platform.Domain.Enum;
using SpocOrbit.Platform.Domain.Exceptions;

namespace SpocOrbit.Platform.Application.Services;

/// <summary>
/// DG-ON-013 Flow 1: audit history, snapshot detail (always read from the stored snapshot, never from current findings), snapshot
/// comparison, issue lifecycle and the monitoring overview. Every call is organization-scoped and, where a website is involved,
/// website-scoped; another tenant's snapshot, comparison or issue is reported as not found.
/// </summary>
public sealed class AuditHistoryService : IAuditHistoryService
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private const int DefaultRangeDays = 30;
    private const int ActivityLimit = 100;

    private readonly IAuditHistoryRepository _history;
    private readonly IAuditSnapshotRepository _snapshots;
    private readonly IWebsiteRepository _websites;
    private readonly IIssueStatusRepository _issueStatus;
    private readonly IClock _clock;
    private readonly ILogger<AuditHistoryService> _logger;

    public AuditHistoryService(IAuditHistoryRepository history, IAuditSnapshotRepository snapshots, IWebsiteRepository websites,
        IIssueStatusRepository issueStatus, IClock clock, ILogger<AuditHistoryService> logger)
    {
        _issueStatus = issueStatus;
        _history = history;
        _snapshots = snapshots;
        _websites = websites;
        _clock = clock;
        _logger = logger;
    }

    // ---------------- overview ----------------

    public async Task<AuditMonitoringOverviewDto> GetOverviewAsync(Guid organizationId, Guid websiteId, DateTimeOffset? from, DateTimeOffset? to, CancellationToken ct = default)
    {
        await RequireWebsiteAsync(organizationId, websiteId, ct);

        // Consistent boundaries: [from, to) in UTC, previous period is the immediately preceding window of equal length.
        var end = (to ?? _clock.UtcNow).ToUniversalTime();
        var start = (from ?? end.AddDays(-DefaultRangeDays)).ToUniversalTime();
        var previousStart = start - (end - start);

        var current = await PeriodStatsAsync(organizationId, websiteId, start, end, ct);
        var previous = await PeriodStatsAsync(organizationId, websiteId, previousStart, start, ct);
        var hasPrevious = previous.TotalAudits > 0 || previous.NewIssues + previous.ResolvedIssues + previous.RegressedIssues > 0;

        var trend = await _history.GetTrendAsync(organizationId, websiteId, start, end, ct);
        var distribution = await _history.GetLifecycleDistributionAsync(organizationId, websiteId, ct);
        var latest = await _history.GetLatestSnapshotAsync(organizationId, websiteId, ct);

        return new AuditMonitoringOverviewDto(websiteId, start, end, current, hasPrevious ? previous : null,
            distribution.Where(d => d.Key == nameof(IssueLifecycleState.Persistent)).Select(d => d.Count).FirstOrDefault(),
            trend.Select(t => new TrendPointDto(t.SnapshotId, t.SnapshotCreatedAt, t.TotalIssues, t.NewIssues, t.ResolvedIssues, t.RegressedIssues, t.OverallScore)).ToList(),
            distribution.Select(d => new DistributionItemDto(d.Key, d.Count)).ToList(),
            latest is null ? null : new SeveritySummaryDto(latest.CriticalIssues, latest.HighIssues, latest.MediumIssues, latest.LowIssues),
            latest is null ? AuditHistoryRules.Unavailable : AuditHistoryRules.Available);
    }

    private async Task<OverviewPeriodStatsDto> PeriodStatsAsync(Guid org, Guid websiteId, DateTimeOffset from, DateTimeOffset to, CancellationToken ct)
    {
        var runs = await _history.GetAuditRunStatsAsync(org, websiteId, from, to, ct);
        var counts = await _history.GetLifecycleCountsAsync(org, websiteId, from, to, ct);
        return new OverviewPeriodStatsDto(runs.Total, runs.Completed, runs.Failed, runs.Cancelled, counts.NewIssues, counts.ResolvedIssues, counts.RegressedIssues);
    }

    // ---------------- history / detail ----------------

    public async Task<PagedResult<AuditHistoryItemDto>> ListHistoryAsync(Guid organizationId, Guid websiteId, AuditHistoryFilter filter, CancellationToken ct = default)
    {
        await RequireWebsiteAsync(organizationId, websiteId, ct);
        var page = await _history.ListSnapshotsAsync(organizationId, websiteId, filter, ct);
        return new PagedResult<AuditHistoryItemDto>(page.Items.Select(ToItem).ToList(), filter.Page, filter.PageSize, page.Total);
    }

    public async Task<AuditSnapshotDetailDto> GetSnapshotAsync(Guid organizationId, Guid websiteId, Guid snapshotId, CancellationToken ct = default)
    {
        var s = await RequireSnapshotAsync(organizationId, websiteId, snapshotId, ct);
        var events = await _history.ListEventsForJobAsync(organizationId, s.CrawlJobId, ActivityLimit, ct);
        var categories = Deserialize<List<CategoryCountDto>>(s.CategorySummaryJson) ?? new List<CategoryCountDto>();

        return new AuditSnapshotDetailDto(ToItem(s), new SeveritySummaryDto(s.CriticalIssues, s.HighIssues, s.MediumIssues, s.LowIssues),
            new AuditScoresDto(s.OverallScore, s.TechnicalScore, s.ContentScore, s.AccessibilityScore, s.PerformanceScore),
            categories, ParseElement(s.SummaryJson), ParseElement(s.MetricsJson), events.Select(ToEvent).ToList(), AuditHistoryRules.Available);
    }

    public async Task<PagedResult<SnapshotIssueDto>> ListSnapshotIssuesAsync(Guid organizationId, Guid websiteId, Guid snapshotId, SnapshotIssueFilter filter, CancellationToken ct = default)
    {
        await RequireSnapshotAsync(organizationId, websiteId, snapshotId, ct);
        var page = await _history.ListSnapshotIssuesAsync(organizationId, snapshotId, filter, ct);
        return new PagedResult<SnapshotIssueDto>(
            page.Items.Select(i => new SnapshotIssueDto(i.FindingId, i.Fingerprint, i.RuleCode, i.RuleVersion, i.Category,
                AuditHistoryRules.SeverityLabel(i.Severity), i.PageUrl, i.Description)).ToList(),
            filter.Page, filter.PageSize, page.Total);
    }

    public async Task<PagedResult<SnapshotPageDto>> ListSnapshotPagesAsync(Guid organizationId, Guid websiteId, Guid snapshotId, int page, int pageSize, string? search, CancellationToken ct = default)
    {
        await RequireSnapshotAsync(organizationId, websiteId, snapshotId, ct);
        var rows = await _history.ListSnapshotPagesAsync(organizationId, snapshotId, page, pageSize, search, ct);
        return new PagedResult<SnapshotPageDto>(
            rows.Items.Select(p => new SnapshotPageDto(p.Url, ((CrawlPageStatus)p.Status).ToString(), p.StatusCode, p.Title, p.Depth, p.FetchedAt, p.FinalUrl, p.SkippedReason)).ToList(),
            page, pageSize, rows.Total);
    }

    public async Task<PagedResult<SnapshotRecommendationDto>> ListSnapshotRecommendationsAsync(Guid organizationId, Guid websiteId, Guid snapshotId, int page, int pageSize, CancellationToken ct = default)
    {
        await RequireSnapshotAsync(organizationId, websiteId, snapshotId, ct);
        var rows = await _history.ListSnapshotRecommendationsAsync(organizationId, snapshotId, page, pageSize, ct);
        return new PagedResult<SnapshotRecommendationDto>(
            rows.Items.Select(r => new SnapshotRecommendationDto(r.Id, r.RuleCode, r.FixType, r.ConfidenceBand, ((FixReviewStatus)r.Status).ToString(), r.GeneratedAt)).ToList(),
            page, pageSize, rows.Total);
    }

    // ---------------- comparison ----------------

    public async Task<AuditComparisonDto> CompareAsync(Guid organizationId, Guid userId, Guid websiteId, Guid fromSnapshotId, Guid toSnapshotId, CancellationToken ct = default)
    {
        if (fromSnapshotId == toSnapshotId)
        {
            throw Invalid("toSnapshotId", "Choose two different audits to compare.");
        }

        await RequireWebsiteAsync(organizationId, websiteId, ct);
        var from = await _history.GetSnapshotAsync(organizationId, fromSnapshotId, ct) ?? throw new NotFoundException("AuditSnapshot", fromSnapshotId);
        var to = await _history.GetSnapshotAsync(organizationId, toSnapshotId, ct) ?? throw new NotFoundException("AuditSnapshot", toSnapshotId);

        if (from.WebsiteId != websiteId || to.WebsiteId != websiteId)
        {
            throw Invalid("toSnapshotId", "Both audits must belong to the selected website.");
        }
        if (from.SnapshotCreatedAt > to.SnapshotCreatedAt)
        {
            // The user may pick the audits in either order: the older one is always the baseline, so the stored pair stays unique.
            (from, to) = (to, from);
            (fromSnapshotId, toSnapshotId) = (toSnapshotId, fromSnapshotId);
        }

        var existing = await _history.GetComparisonByPairAsync(organizationId, fromSnapshotId, toSnapshotId, ct);
        if (existing is not null)
        {
            return ToComparison(existing, null);
        }

        var fromIssues = await _history.GetAllSnapshotIssuesAsync(organizationId, fromSnapshotId, ct);
        var toIssues = await _history.GetAllSnapshotIssuesAsync(organizationId, toSnapshotId, ct);
        var fromPages = await _history.GetAllSnapshotPagesAsync(organizationId, fromSnapshotId, ct);
        var toPages = await _history.GetAllSnapshotPagesAsync(organizationId, toSnapshotId, ct);
        var seen = await _history.GetPreviouslySeenFingerprintsAsync(organizationId, websiteId, fromSnapshotId, toSnapshotId, from.SnapshotCreatedAt, ct);

        var result = SnapshotComparer.Compare(from, to, fromIssues, toIssues, new HashSet<string>(seen, StringComparer.Ordinal), fromPages, toPages);
        var delta = result.ScoreDifferences.FirstOrDefault(d => d.Metric == "overall")?.Delta;
        var saved = await _history.SaveComparisonAsync(organizationId, userId, result, delta, JsonSerializer.Serialize(result, Json), ct);

        _logger.LogInformation("Audit comparison {ComparisonId} stored for website {WebsiteId} ({New} new, {Resolved} resolved, {Regressed} regressed)",
            saved.Id, websiteId, result.Totals.New, result.Totals.Resolved, result.Totals.Regressed);
        return ToComparison(saved, null);
    }

    public async Task<PagedResult<AuditComparisonListItemDto>> ListComparisonsAsync(Guid organizationId, Guid websiteId, int page, int pageSize, CancellationToken ct = default)
    {
        await RequireWebsiteAsync(organizationId, websiteId, ct);
        var rows = await _history.ListComparisonsAsync(organizationId, websiteId, page, pageSize, ct);
        return new PagedResult<AuditComparisonListItemDto>(
            rows.Items.Select(r => new AuditComparisonListItemDto(r.Id, r.WebsiteId, r.FromSnapshotId, r.ToSnapshotId, r.RuleSetVersionsDiffer,
                r.NewCount, r.ResolvedCount, r.PersistentCount, r.RegressedCount, r.ScoreDelta, r.CreatedAt)).ToList(),
            page, pageSize, rows.Total);
    }

    public async Task<AuditComparisonDto> GetComparisonAsync(Guid organizationId, Guid websiteId, Guid comparisonId, string? classification, CancellationToken ct = default)
    {
        var row = await _history.GetComparisonAsync(organizationId, comparisonId, ct);
        if (row is null || row.WebsiteId != websiteId)
        {
            throw new NotFoundException("AuditComparison", comparisonId);
        }
        return ToComparison(row, classification);
    }

    // ---------------- lifecycle ----------------

    public async Task<PagedResult<IssueLifecycleItemDto>> ListLifecycleAsync(Guid organizationId, Guid websiteId, LifecycleFilter filter, CancellationToken ct = default)
    {
        await RequireWebsiteAsync(organizationId, websiteId, ct);
        // GAP-18: the legacy None filter reads as Open (the repository also matches legacy None rows for Open).
        if (string.Equals(filter.ReviewStatus, IssueStatuses.LegacyNone, StringComparison.OrdinalIgnoreCase))
        {
            filter = filter with { ReviewStatus = IssueStatuses.Open };
        }
        var page = await _history.ListLifecycleAsync(organizationId, websiteId, filter, ct);
        return new PagedResult<IssueLifecycleItemDto>(page.Items.Select(ToItem).ToList(), filter.Page, filter.PageSize, page.Total);
    }

    // ---- Design gap 6: CSV downloads ----

    private const int ExportPageSize = 500;

    public async Task<AuditHistoryExportDto> ExportHistoryAsync(Guid organizationId, Guid websiteId, AuditHistoryFilter filter, CancellationToken ct = default)
    {
        await RequireWebsiteAsync(organizationId, websiteId, ct);
        return new AuditHistoryExportDto($"audit-history-{_clock.UtcNow:yyyyMMdd-HHmm}.csv", (stream, token) => WriteCsvAsync(stream,
            "Audit,Type,Status,Started,Completed,Pages scanned,Total issues,New,Resolved,Persistent,Regressed,Score,Rule set",
            async page => (await _history.ListSnapshotsAsync(organizationId, websiteId, filter with { Page = page, PageSize = ExportPageSize }, token)).Items
                .Select(ToItem)
                .Select(i => Line(i.Name, i.AuditType, i.AuditStatus, Iso(i.StartedAt), Iso(i.CompletedAt), Num(i.PagesScanned), Num(i.TotalIssues),
                    Num(i.NewIssues), Num(i.ResolvedIssues), Num(i.PersistentIssues), Num(i.RegressedIssues),
                    i.OverallScore?.ToString(CultureInfo.InvariantCulture), i.RuleSetVersion))
                .ToList(),
            token));
    }

    public async Task<AuditHistoryExportDto> ExportSnapshotAsync(Guid organizationId, Guid websiteId, Guid snapshotId, CancellationToken ct = default)
    {
        var snapshot = await RequireSnapshotAsync(organizationId, websiteId, snapshotId, ct);
        var name = string.IsNullOrWhiteSpace(snapshot.SnapshotName) ? snapshot.Id.ToString("N")[..8] : snapshot.SnapshotName;
        return new AuditHistoryExportDto($"audit-snapshot-{SafeFilePart(name)}.csv", (stream, token) => WriteCsvAsync(stream,
            "Rule,Rule version,Category,Severity,Page URL,Description,Fingerprint",
            async page => (await _history.ListSnapshotIssuesAsync(organizationId, snapshotId, new SnapshotIssueFilter(page, ExportPageSize, null, null, null), token)).Items
                .Select(i => Line(i.RuleCode, i.RuleVersion, i.Category, AuditHistoryRules.SeverityLabel(i.Severity), i.PageUrl, i.Description, i.Fingerprint))
                .ToList(),
            token));
    }

    /// <summary>Writes the header and then one page of rows at a time, up to <see cref="AuditHistoryRules.MaxExportRows"/>; a cut file says so.</summary>
    private static async Task WriteCsvAsync(Stream stream, string header, Func<int, Task<List<string>>> loadPage, CancellationToken ct)
    {
        await using var w = new StreamWriter(stream, new UTF8Encoding(false), 4096, leaveOpen: true);
        await w.WriteLineAsync(header.AsMemory(), ct);
        var written = 0;
        for (var page = 1; ; page++)
        {
            var lines = await loadPage(page);
            foreach (var line in lines)
            {
                if (written >= AuditHistoryRules.MaxExportRows)
                {
                    await w.WriteLineAsync($"# Export stopped at {AuditHistoryRules.MaxExportRows} rows; narrow the filters to export the rest.".AsMemory(), ct);
                    await w.FlushAsync(ct);
                    return;
                }
                await w.WriteLineAsync(line.AsMemory(), ct);
                written++;
            }
            if (lines.Count < ExportPageSize) break;
        }
        await w.FlushAsync(ct);
    }

    private static string Line(params string?[] cells) => string.Join(',', cells.Select(Cell));

    private static string Num(int value) => value.ToString(CultureInfo.InvariantCulture);

    /// <summary>Text cells starting with = + - @ (or control characters) are prefixed so a spreadsheet never evaluates them as a formula.</summary>
    private static string Cell(string? value)
    {
        if (string.IsNullOrEmpty(value)) return string.Empty;
        var s = "=+-@\t\r".IndexOf(value[0]) >= 0 ? "'" + value : value;
        return s.IndexOfAny(new[] { ',', '"', '\n', '\r' }) >= 0 ? "\"" + s.Replace("\"", "\"\"") + "\"" : s;
    }

    private static string? Iso(DateTimeOffset? value) => value?.UtcDateTime.ToString("yyyy-MM-dd HH:mm 'UTC'", CultureInfo.InvariantCulture);

    private static string SafeFilePart(string value)
    {
        var s = new string(value.Select(c => char.IsLetterOrDigit(c) || c is '-' or '_' ? c : '-').ToArray()).Trim('-');
        return s.Length == 0 ? "audit" : s[..Math.Min(60, s.Length)];
    }

    public async Task<IReadOnlyList<IssueLifecycleEventDto>> GetIssueHistoryAsync(Guid organizationId, Guid websiteId, Guid findingId, CancellationToken ct = default)
    {
        var state = await RequireIssueAsync(organizationId, websiteId, findingId, ct);
        var events = await _history.ListEventsForIssueAsync(organizationId, websiteId, state.Fingerprint, ct);
        return events.Select(ToEvent).ToList();
    }

    public async Task<IssueLifecycleItemDto> UpdateReviewStatusAsync(Guid organizationId, Guid userId, Guid websiteId, Guid findingId, string reviewStatus, CancellationToken ct = default)
    {
        // GAP-18: the Issue Lifecycle endpoint is a thin wrapper over the unified status workflow.
        var next = IssueStatuses.Normalize(reviewStatus) ?? throw Invalid("reviewStatus", IssueStatuses.SettableMessage);

        var state = await RequireIssueAsync(organizationId, websiteId, findingId, ct);
        if (IssueStatuses.Canonical(state.ReviewStatus) == next)
        {
            return ToItem(state); // idempotent repeat
        }

        // Only the user's status changes; the lifecycle classification (New/Persistent/Resolved/Regressed) is left as is.
        await SetIssueStatusAsync(organizationId, userId, websiteId, IssueStatusTarget.ForFinding(findingId), next, ct);
        var updated = state.Copy();
        updated.ReviewStatus = next;
        return ToItem(updated);
    }

    // ---------------- GAP-18: unified issue status ----------------

    public async Task<IssueStatusChangeDto> SetIssueStatusAsync(Guid organizationId, Guid userId, Guid websiteId, IssueStatusTarget target, string status,
        CancellationToken ct = default)
    {
        var next = IssueStatuses.Normalize(status) ?? throw Invalid("status", IssueStatuses.SettableMessage);
        if (target.FindingId is null && string.IsNullOrWhiteSpace(target.RuleCode))
        {
            throw Invalid("target", "A finding or a rule is required.");
        }

        await RequireWebsiteAsync(organizationId, websiteId, ct);
        var counts = await _issueStatus.GetTargetCountsAsync(organizationId, websiteId, target, ct);
        if (counts.OpenFindings + counts.IgnoredFindings + counts.ResolvedFindings == 0 && counts.Issues == 0)
        {
            if (target.FindingId is { } id) throw new NotFoundException("Issue", id);
            throw new ConflictException("This issue has no findings to update.");
        }

        // GAP-10 rule kept: an issue ignored website-wide must be reopened before it can be marked fixed.
        if (next == IssueStatuses.Fixed && counts.IgnoredFindings > 0 && counts.OpenFindings == 0)
        {
            throw new ConflictException("This issue is ignored. Reopen it first.");
        }

        var applied = await _issueStatus.ApplyAsync(organizationId, websiteId, target, next, IssueStatuses.ToFindingStatus(next), userId, _clock.UtcNow, ct);
        _logger.LogInformation("Issue status set to {Status} for rule {RuleCode} / finding {FindingId} on website {WebsiteId}: {Issues} issue(s), {Findings} finding(s) changed",
            next, target.RuleCode, target.FindingId, websiteId, applied.Issues, applied.Findings);
        return new IssueStatusChangeDto(next, counts.OpenFindings + counts.IgnoredFindings, applied.Issues);
    }

    // ---------------- helpers ----------------

    private async Task RequireWebsiteAsync(Guid organizationId, Guid websiteId, CancellationToken ct)
    {
        _ = await _websites.GetAsync(organizationId, websiteId, ct) ?? throw new NotFoundException("Website", websiteId);
    }

    private async Task<SnapshotRow> RequireSnapshotAsync(Guid organizationId, Guid websiteId, Guid snapshotId, CancellationToken ct)
    {
        var snapshot = await _history.GetSnapshotAsync(organizationId, snapshotId, ct);
        if (snapshot is null || snapshot.WebsiteId != websiteId)
        {
            throw new NotFoundException("AuditSnapshot", snapshotId);
        }
        return snapshot;
    }

    private async Task<LifecycleStateRow> RequireIssueAsync(Guid organizationId, Guid websiteId, Guid findingId, CancellationToken ct)
    {
        var state = await _history.GetStateByFindingAsync(organizationId, findingId, ct);
        if (state is null || state.WebsiteId != websiteId)
        {
            throw new NotFoundException("Issue", findingId);
        }
        return state;
    }

    private static ValidationException Invalid(string field, string message) =>
        new(new Dictionary<string, string[]> { [field] = new[] { message } });

    private static AuditHistoryItemDto ToItem(SnapshotRow s) => new(
        s.Id, s.CrawlJobId, s.WebsiteId, s.SnapshotName ?? $"Audit {s.CrawlJobId:N}", s.SnapshotType, s.AuditStatus,
        s.AuditStartedAt, s.AuditCompletedAt, s.PagesCrawled, s.TotalIssues, s.NewIssues, s.ResolvedIssues,
        Math.Max(0, s.TotalIssues - s.NewIssues - s.RegressedIssues), s.RegressedIssues, s.OverallScore, s.RuleSetVersion, s.SnapshotCreatedAt);

    private static IssueLifecycleItemDto ToItem(LifecycleStateRow s) => new(s.FindingId, s.Fingerprint, s.RuleCode, s.PageUrl,
        s.Classification, IssueStatuses.Canonical(s.ReviewStatus), s.FirstDetectedAt, s.LastDetectedAt, s.ResolvedAt, s.ReappearedAt, s.LastCrawlJobId,
        s.Severity is { } sev ? AuditHistoryRules.SeverityLabel(sev) : null,
        s.Category is { } cat && Enum.IsDefined(typeof(SeoCategory), cat) ? ((SeoCategory)cat).ToString() : null);

    private static IssueLifecycleEventDto ToEvent(LifecycleEventRow e) => new(e.Id, e.WebsiteId, e.Fingerprint, e.FindingId, e.RuleCode,
        e.PageUrl, e.PreviousClassification, e.NewClassification, e.PreviousReviewStatus, e.NewReviewStatus, e.FirstDetectedAt,
        e.LastDetectedAt, e.ResolvedAt, e.ReappearedAt, e.CrawlJobId, e.ChangedBy, e.CreatedAt);

    private static AuditComparisonDto ToComparison(ComparisonRow row, string? classification)
    {
        var result = Deserialize<AuditComparisonResult>(row.ResultJson)
            ?? throw new InvalidOperationException("Stored audit comparison could not be read.");
        if (!string.IsNullOrWhiteSpace(classification) && !classification.Equals("All", StringComparison.OrdinalIgnoreCase))
        {
            result = result with { Issues = result.Issues.Where(i => i.Classification.Equals(classification, StringComparison.OrdinalIgnoreCase)).ToList() };
        }
        return new AuditComparisonDto(row.Id, row.CreatedAt, result);
    }

    private static T? Deserialize<T>(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return default;
        }
        try
        {
            return JsonSerializer.Deserialize<T>(json, Json);
        }
        catch (JsonException)
        {
            return default;
        }
    }

    private static JsonElement? ParseElement(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return null;
        }
        try
        {
            using var doc = JsonDocument.Parse(json);
            return doc.RootElement.Clone();
        }
        catch (JsonException)
        {
            return null;
        }
    }
}

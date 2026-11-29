using Microsoft.Extensions.Logging;
using SpocOrbit.Platform.Application.Configuration;
using SpocOrbit.Platform.Application.Dashboard;
using SpocOrbit.Platform.Application.Models.Dashboard;
using SpocOrbit.Platform.Application.Models.Problems;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Application.Ports.Out;
using SpocOrbit.Platform.Domain.Abstractions;
using SpocOrbit.Platform.Domain.Constants;
using SpocOrbit.Platform.Domain.Enum;
using SpocOrbit.Platform.Domain.Exceptions;

namespace SpocOrbit.Platform.Application.Services;

/// <summary>
/// BE-DASH-001: main dashboard aggregation. It owns no tables and no second algorithm: plan comes from <see cref="IPlanService"/>,
/// open problems from <see cref="IProblemService"/> (same "current, not resolved" rule as the Problems dashboard), the health score is
/// the stored snapshot score (OFF-REMOVE-001: the Off-Page campaign/ROI section was removed). Tenant: the organization is always the caller's; a website
/// outside it is a 404 (checked before anything is read or cached). Unknown figures are "unavailable" with a reason, never 0. An optional
/// section that fails is logged and reported unavailable (the response is marked partial) instead of failing the others.
/// </summary>
public sealed class DashboardService : IDashboardService
{
    private const string WeekBoundary = "ISO week: Monday 00:00 to next Monday 00:00 in the requested timezone (UTC by default)";

    private readonly IDashboardRepository _repo;
    private readonly IWebsiteRepository _websites;
    private readonly IProblemService _problems;
    private readonly IPlanService _plans;
    private readonly IEntitlementService _entitlements;
    private readonly IDashboardCache _cache;
    private readonly IClock _clock;
    private readonly DashboardOptions _options;
    private readonly ILogger<DashboardService> _logger;

    public DashboardService(IDashboardRepository repo, IWebsiteRepository websites, IProblemService problems, IPlanService plans,
        IEntitlementService entitlements, IDashboardCache cache,
        IClock clock, DashboardOptions options, ILogger<DashboardService> logger)
    {
        _repo = repo;
        _websites = websites;
        _problems = problems;
        _plans = plans;
        _entitlements = entitlements;
        _cache = cache;
        _clock = clock;
        _options = options;
        _logger = logger;
    }

    public Task<DashboardSummaryDto> GetSummaryAsync(Guid organizationId, DashboardQuery query, CancellationToken ct = default) =>
        CachedAsync(organizationId, "summary", query, null, async (scope, period) =>
        {
            var failed = false;
            var websiteId = query.WebsiteId;

            var monitored = await Optional(() => _repo.CountMonitoredWebsitesAsync(organizationId, websiteId, ct), "Websites monitored", () => failed = true);
            var open = await Optional(async () => (await _problems.GetOverviewAsync(organizationId, ProblemScope(websiteId), ct)).CurrentProblemCount,
                "Open problems", () => failed = true);

            var (weekStart, weekEnd) = DashboardPeriod.WeekBounds(_clock.UtcNow, period.Zone);
            var scans = await Optional(() => _repo.CountCompletedScansAsync(organizationId, websiteId, weekStart, weekEnd, ct),
                "Weekly scans", () => failed = true);

            var plan = await OptionalPlan(async () =>
            {
                var current = await _plans.GetCurrentPlanAsync(organizationId, ct);
                return new DashboardPlanDto(current.Plan.Code, current.Plan.Name, current.Status, current.CurrentPeriodEnd);
            }, "Current plan", () => failed = true);

            return new DashboardSummaryDto(scope,
                ToMetric(monitored, "Websites could not be counted right now."),
                ToMetric(open, "Open problems could not be counted right now."),
                ToMetric(scans, "Scan history could not be read right now."),
                new DashboardWeekDto(weekStart, weekEnd, period.ZoneId, WeekBoundary),
                ToMetric(plan, "The current plan could not be read right now."),
                failed);
        }, ct);

    public Task<SeoHealthDto> GetSeoHealthAsync(Guid organizationId, DashboardQuery query, CancellationToken ct = default) =>
        CachedAsync(organizationId, "seo-health", query, null, async (scope, _) =>
        {
            var rows = await _repo.ListLatestHealthAsync(organizationId, query.WebsiteId, ct);
            if (rows.Count == 0)
            {
                return new SeoHealthDto(scope, false, "No completed scan with a health score yet.", null, 100,
                    new Dictionary<string, int>(), null, 0);
            }

            // The score is the stored snapshot score (produced by the existing audit snapshot flow); the dashboard only averages the
            // latest score of each website. It never recomputes a second score.
            var score = Math.Round(rows.Average(r => r.OverallScore), 1);
            IReadOnlyDictionary<string, int> categories = new Dictionary<string, int>();
            try
            {
                categories = (await _problems.GetOverviewAsync(organizationId, ProblemScope(query.WebsiteId), ct)).ByCategory;
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _logger.LogWarning(ex, "Dashboard SEO health categories unavailable");
            }

            return new SeoHealthDto(scope, true, null, score, 100, categories, rows.Max(r => r.CompletedAt), rows.Count);
        }, ct);

    public Task<IssuesTrendDto> GetIssuesTrendAsync(Guid organizationId, DashboardQuery query, CancellationToken ct = default) =>
        CachedAsync(organizationId, "issues-trend", query, null, async (scope, period) =>
        {
            var series = new[]
            {
                new TrendSeriesDto("new", "New issues"), new TrendSeriesDto("resolved", "Resolved issues"),
                new TrendSeriesDto("regressed", "Regressed issues"), new TrendSeriesDto("open", "Open issues (latest snapshot of the day)")
            };

            var comparisons = await _repo.ListTrendComparisonsAsync(organizationId, query.WebsiteId, period.StartUtc, period.EndUtcExclusive, ct);
            var snapshots = await _repo.ListTrendSnapshotsAsync(organizationId, query.WebsiteId, period.StartUtc, period.EndUtcExclusive, ct);
            if (comparisons.Count == 0 && snapshots.Count == 0)
            {
                return new IssuesTrendDto(scope, false, "No audit history exists for the selected period.", series, Array.Empty<DashboardTrendPointDto>());
            }

            var created = comparisons.GroupBy(c => DashboardPeriod.LocalDate(c.At, period.Zone))
                .ToDictionary(g => g.Key, g => (New: g.Sum(x => x.NewCount), Resolved: g.Sum(x => x.ResolvedCount), Regressed: g.Sum(x => x.RegressedCount)));

            // Open issues: the last snapshot of each website on a day, summed across websites.
            var open = snapshots.GroupBy(s => DashboardPeriod.LocalDate(s.At, period.Zone))
                .ToDictionary(g => g.Key, g => g.GroupBy(s => s.WebsiteId).Sum(w => w.OrderByDescending(s => s.At).First().TotalIssues));

            var points = new List<DashboardTrendPointDto>();
            for (var day = period.From; day <= period.To; day = day.AddDays(1))
            {
                created.TryGetValue(day, out var c);
                points.Add(new DashboardTrendPointDto(day, c.New, c.Resolved, c.Regressed, open.TryGetValue(day, out var o) ? o : null));
            }

            return new IssuesTrendDto(scope, true, null, series, points);
        }, ct);

    public Task<DashboardWebsitesDto> GetWebsitesAsync(Guid organizationId, DashboardQuery query, int page, int pageSize, CancellationToken ct = default) =>
        CachedAsync(organizationId, $"websites:{page}:{pageSize}", query, null, async (scope, _) =>
        {
            var rows = await _repo.ListWebsiteOverviewAsync(organizationId, query.WebsiteId, (page - 1) * pageSize, pageSize, ct);
            var items = rows.Select(r => new DashboardWebsiteDto(r.Id, r.Name, r.Url, ((WebsiteStatus)r.Status).ToString(),
                ((WebsiteVerificationStatus)r.VerificationStatus).ToString(), r.ScheduleEnabled, r.LastScanAt, r.HealthScore, r.OpenIssues,
                $"/websites/{r.Id}")).ToList();
            return new DashboardWebsitesDto(scope, items, page, pageSize, rows.Count == 0 ? 0 : rows[0].TotalCount);
        }, ct);

    public Task<RecentActivityDto> GetRecentActivityAsync(Guid organizationId, DashboardQuery query, int limit, CancellationToken ct = default) =>
        CachedAsync(organizationId, $"recent-activity:{limit}", query, null, async (scope, _) =>
        {
            var rows = await _repo.ListRecentActivityAsync(organizationId, query.WebsiteId, limit, ct);
            var items = rows.OrderByDescending(r => r.OccurredAt).Take(limit)
                .Select(r => new ActivityItemDto($"{r.Source}.{r.Action}".ToLowerInvariant(), Describe(r), r.OccurredAt, r.WebsiteId, $"/websites/{r.WebsiteId}"))
                .ToList();
            return new RecentActivityDto(scope, items);
        }, ct);

    public Task<DashboardCapabilitiesDto> GetCapabilitiesAsync(Guid organizationId, IReadOnlyCollection<string> roles, DashboardQuery query, CancellationToken ct = default)
    {
        var canAct = roles.Any(r => r.Equals(nameof(OrganizationRole.Owner), StringComparison.OrdinalIgnoreCase)
                                    || r.Equals(nameof(OrganizationRole.Admin), StringComparison.OrdinalIgnoreCase)
                                    || r.Equals(nameof(OrganizationRole.Member), StringComparison.OrdinalIgnoreCase));
        return CachedAsync(organizationId, $"capabilities:{(canAct ? "member" : "none")}", query, null, async (scope, _) =>
        {
            const string forbidden = "Your role does not allow this action.";
            var actions = new List<CapabilityDto>();

            // Add Website: role + the plan's website limit (read-only snapshot; creation re-checks it).
            actions.Add(await CapabilityAsync("addWebsite", canAct, forbidden, async () =>
            {
                var usage = await _entitlements.GetSnapshotAsync(organizationId, ct);
                var item = usage.Items.FirstOrDefault(i => i.FeatureCode == FeatureCodes.MaxWebsites);
                if (item is { Enabled: false }) return ("not_in_plan", "Websites are not included in the current plan.");
                if (item is { LimitReached: true }) return ("limit_reached", "The plan's website limit has been reached.");
                return (null, null);
            }));

            var hasWebsite = false;
            string? websiteReason = null;
            try
            {
                hasWebsite = await _repo.CountMonitoredWebsitesAsync(organizationId, query.WebsiteId, ct) > 0;
                websiteReason = hasWebsite ? null : "Add and keep at least one active website first.";
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _logger.LogWarning(ex, "Dashboard capabilities could not count websites");
                websiteReason = "Website state could not be read right now.";
            }

            actions.Add(await CapabilityAsync("runScan", canAct, forbidden, async () =>
            {
                if (!hasWebsite) return ("no_active_website", websiteReason);
                if (query.WebsiteId is { } id && await _repo.HasActiveCrawlAsync(organizationId, id, ct))
                    return ("scan_in_progress", "A scan is already running for this website.");
                return (null, null);
            }));

            return new DashboardCapabilitiesDto(scope, actions);
        }, ct);
    }

    // ---------------------------------------------------------------------------------------------------------------

    /// <summary>Verifies the website belongs to the organization (404 otherwise), resolves the period, then serves the section from the
    /// cache. The key starts with the organization and carries website, range, timezone and the section's own scope.</summary>
    private async Task<T> CachedAsync<T>(Guid organizationId, string section, DashboardQuery query, string? extraKey,
        Func<DashboardScopeDto, DashboardPeriod, Task<T>> build, CancellationToken ct)
    {
        var zone = DashboardPeriod.ResolveZone(query.TimeZone)
            ?? throw new ValidationException(new Dictionary<string, string[]> { ["timeZone"] = new[] { "Unknown timezone." } });
        var now = _clock.UtcNow;
        var period = DashboardPeriod.Create(query.From, query.To, zone, now, _options.DefaultRangeDays);
        if (period.To < period.From || period.To.DayNumber - period.From.DayNumber + 1 > DashboardLimits.MaxRangeDays)
        {
            throw new ValidationException(new Dictionary<string, string[]>
            {
                ["range"] = new[] { $"The range must be ordered and at most {DashboardLimits.MaxRangeDays} days." }
            });
        }

        if (query.WebsiteId is { } websiteId)
        {
            _ = await _websites.GetAsync(organizationId, websiteId, ct) ?? throw new NotFoundException("Website", websiteId);
        }

        var scope = new DashboardScopeDto(organizationId, query.WebsiteId, period.From, period.To, period.ZoneId, now);
        var key = $"{section}:{query.WebsiteId?.ToString("N") ?? "all"}:{period.From:yyyyMMdd}:{period.To:yyyyMMdd}:{period.ZoneId}:{extraKey}";
        var (value, _) = await _cache.GetOrCreateAsync(organizationId, key, TimeSpan.FromSeconds(Math.Max(1, _options.CacheSeconds)),
            () => build(scope, period));
        return value;
    }

    private async Task<T?> Optional<T>(Func<Task<T>> read, string section, Action markFailed) where T : struct
    {
        try
        {
            return await read();
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogWarning(ex, "Dashboard section {Section} unavailable", section);
            markFailed();
            return null;
        }
    }

    private async Task<DashboardPlanDto?> OptionalPlan(Func<Task<DashboardPlanDto>> read, string section, Action markFailed)
    {
        try
        {
            return await read();
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogWarning(ex, "Dashboard section {Section} unavailable", section);
            markFailed();
            return null;
        }
    }

    private static DashboardMetric<T> ToMetric<T>(T? value, string reason) where T : struct =>
        value is null ? DashboardMetric<T>.Unavailable(reason) : DashboardMetric<T>.Of(value.Value);

    private static DashboardPlanMetric ToMetric(DashboardPlanDto? value, string reason) =>
        value is null ? new DashboardPlanMetric(false, null, reason) : new DashboardPlanMetric(true, value, null);

    private static ProblemFilters ProblemScope(Guid? websiteId) => new(websiteId, null, null, null, null, null);

    private static async Task<CapabilityDto> CapabilityAsync(string action, bool canAct, string forbidden,
        Func<Task<(string? Code, string? Message)>> check)
    {
        if (!canAct) return new CapabilityDto(action, false, "forbidden", forbidden);
        try
        {
            var (code, message) = await check();
            return new CapabilityDto(action, code is null, code, message);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return new CapabilityDto(action, false, "unavailable", "Availability could not be determined right now.");
        }
    }

    /// <summary>Safe, fixed wording per source. Payload
    /// columns (details, before/after values, CMS responses) are never read.</summary>
    private static string Describe(ActivityRow row)
    {
        var action = Humanize(row.Action);
        return row.Source switch
        {
            "Fix" => $"Fix Center: {action}",
            "Cms" => $"CMS change: {action}",
            "Crawl" => "Scan completed",
            _ => action
        };
    }

    private static string Humanize(string value)
    {
        var chars = new List<char>();
        foreach (var c in value)
        {
            if (c == '_') { chars.Add(' '); continue; }
            if (char.IsUpper(c) && chars.Count > 0 && chars[^1] != ' ') chars.Add(' ');
            chars.Add(chars.Count == 0 ? c : char.ToLowerInvariant(c));
        }

        return new string(chars.ToArray());
    }

}

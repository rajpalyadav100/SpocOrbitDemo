using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using SpocOrbit.Platform.Application.Configuration;
using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.Performance;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Application.Ports.Out;
using SpocOrbit.Platform.Application.Seo.Performance;
using SpocOrbit.Platform.Domain.Abstractions;
using SpocOrbit.Platform.Domain.Constants;
using SpocOrbit.Platform.Domain.Enum;
using SpocOrbit.Platform.Domain.Exceptions;

namespace SpocOrbit.Platform.Application.Services;

/// <summary>
/// DG-ON-012: page performance and Core Web Vitals. Every call first proves the website belongs to the organization (404 otherwise); pages, audits and recommendations are
/// only reached through that website. An audit is queued (one active audit per website, plan-limited per measurement) and executed by the worker target by target (one page on
/// one device) through <see cref="IPagePerformanceProvider"/>: Lab and Field metrics are stored as separate rows, the provider's own score is used unchanged, a metric the
/// provider did not return is simply absent (never 0), and a page that fails is marked and skipped so the audit still completes with partial results. Issues and rule-based
/// recommendations are derived from provider diagnostics only; AI explanations go through the existing AI client with the monthly AI credit meter.
/// </summary>
public sealed class PerformanceService : IPerformanceService
{
    private const string UnavailableNote = "No provider estimate is available for this recommendation.";
    private const string EstimateNote = "Provider estimate of possible savings. It is not a guaranteed performance score improvement.";

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private static readonly string[] ExpectedMetrics = { PerformanceMetricCodes.Lcp, PerformanceMetricCodes.Inp, PerformanceMetricCodes.Cls, PerformanceMetricCodes.Fcp, PerformanceMetricCodes.Ttfb, PerformanceMetricCodes.SpeedIndex };
    // DG-ON-012: TBT exists only as lab data (the lab proxy for INP), so the page detail lists it for Lab only.
    private static readonly string[] LabOnlyMetrics = { PerformanceMetricCodes.Tbt };

    private readonly IPerformanceRepository _repo;
    private readonly IPagePerformanceProvider _provider;
    private readonly IWebsiteRepository _websites;
    private readonly IWebsiteVerificationService _verification;
    private readonly IEntitlementService _entitlements;
    private readonly IRecommendationAiClient _ai;
    private readonly PerformanceOptions _options;
    private readonly IClock _clock;
    private readonly ILogger<PerformanceService> _logger;

    public PerformanceService(IPerformanceRepository repo, IPagePerformanceProvider provider, IWebsiteRepository websites, IWebsiteVerificationService verification,
        IEntitlementService entitlements, IRecommendationAiClient ai, PerformanceOptions options, IClock clock, ILogger<PerformanceService> logger)
    {
        _repo = repo;
        _provider = provider;
        _websites = websites;
        _verification = verification;
        _entitlements = entitlements;
        _ai = ai;
        _options = options;
        _clock = clock;
        _logger = logger;
    }

    // ---- start ----

    public async Task<PerformanceAuditDto> StartAsync(Guid organizationId, Guid userId, Guid websiteId, PerformanceStartInput input, CancellationToken ct = default)
    {
        await EnsureWebsiteAsync(organizationId, websiteId, ct);
        var pageIds = input.PageIds?.Where(p => p != Guid.Empty).Distinct().ToList();
        if (pageIds is { Count: 0 }) pageIds = null;
        if (pageIds is not null && pageIds.Count > _options.MaxPagesPerAudit)
            throw Invalid("pageIds", $"At most {_options.MaxPagesPerAudit} pages can be measured in one audit.");

        var crawlJobId = input.CrawlJobId ?? await _repo.GetLatestCompletedCrawlJobIdAsync(organizationId, websiteId, ct)
            ?? throw new ConflictException("Run a crawl first. Performance audits measure the pages of a completed crawl.");
        return await QueueAsync(organizationId, userId, websiteId, crawlJobId, pageIds, ResolveDevices(input.Devices), ct);
    }

    public async Task<PerformanceAuditDto> AnalyzePageAsync(Guid organizationId, Guid userId, Guid websiteId, Guid pageId, IReadOnlyList<string>? devices, CancellationToken ct = default)
    {
        await EnsureWebsiteAsync(organizationId, websiteId, ct);
        var page = await _repo.GetPageAsync(organizationId, websiteId, pageId, ct) ?? throw new NotFoundException("Page", pageId);
        return await QueueAsync(organizationId, userId, websiteId, page.CrawlJobId, new List<Guid> { pageId }, ResolveDevices(devices), ct);
    }

    private async Task<PerformanceAuditDto> QueueAsync(Guid organizationId, Guid userId, Guid websiteId, Guid crawlJobId, List<Guid>? pageIds, IReadOnlyList<string> devices, CancellationToken ct)
    {
        await _verification.EnsureVerifiedAsync(organizationId, websiteId, ct);
        if (!_provider.IsConfigured) throw new ConflictException("The performance measurement provider is not configured.");

        var take = pageIds?.Count ?? _options.MaxPagesPerAudit;
        var pages = await _repo.ListEligiblePagesAsync(organizationId, websiteId, crawlJobId, pageIds, Math.Max(1, take), ct);
        if (pageIds is not null && pages.Count < pageIds.Count) throw new NotFoundException("Page", pageIds.First(id => pages.All(p => p.CrawlPageId != id)));
        if (pages.Count == 0) throw new ConflictException("This crawl has no pages that can be measured. Run a crawl with HTML extraction first.");

        var targets = pages.SelectMany(p => devices.Select(d => new PerformanceTargetInsert(p.CrawlPageId, p.Url, d))).ToList();
        await _entitlements.EnsureWithinLimitAsync(organizationId, FeatureCodes.OnPagePerformancePages, targets.Count, ct);

        var (id, created) = await _repo.TryEnqueueAsync(organizationId, websiteId, crawlJobId, pageIds is null ? "Website" : "Pages", string.Join(',', devices), _provider.Name, targets, userId, _clock.UtcNow, ct);
        if (!created)
        {
            // An audit of this website is already queued or running: return it unchanged.
            return await GetAuditAsync(organizationId, websiteId, id, ct);
        }

        _logger.LogInformation("Performance audit {AuditId} queued for website {WebsiteId}: {Pages} page(s), {Measurements} measurement(s)", id, websiteId, pages.Count, targets.Count);
        return await GetAuditAsync(organizationId, websiteId, id, ct);
    }

    private static IReadOnlyList<string> ResolveDevices(IReadOnlyList<string>? devices)
    {
        if (devices is null || devices.Count == 0) return PerformanceValidation.AuditDevices;
        var result = new List<string>();
        foreach (var d in devices)
        {
            var canonical = PerformanceValidation.Canonical(d, PerformanceValidation.AuditDevices) ?? throw Invalid("devices", "Devices must be Mobile or Desktop.");
            if (!result.Contains(canonical)) result.Add(canonical);
        }
        return result;
    }

    // ---- worker ----

    public async Task<int> ProcessPendingAsync(TimeSpan lease, CancellationToken ct = default)
    {
        var now = _clock.UtcNow;
        var item = await _repo.ClaimNextAsync(now, now - lease, ct);
        if (item is null) return 0;

        await ExecuteAsync(item, ct);
        return 1;
    }

    private async Task ExecuteAsync(PerformanceWorkItem item, CancellationToken ct)
    {
        try
        {
            while (true)
            {
                ct.ThrowIfCancellationRequested();
                var batch = await _repo.ListPendingTargetsAsync(item.OrganizationId, item.Id, Math.Max(1, _options.TargetBatchSize), ct);
                if (batch.Count == 0) break;

                foreach (var target in batch)
                {
                    await ProcessTargetAsync(item, target, ct);
                    if (_options.DelayBetweenCallsMs > 0) await Task.Delay(_options.DelayBetweenCallsMs, ct);
                }

                var progress = await _repo.CountTargetsAsync(item.OrganizationId, item.Id, ct);
                await _repo.UpdateProgressAsync(item.Id, progress.Total - progress.Pending, progress.Failed, _clock.UtcNow, ct);
            }

            var counts = await _repo.CountTargetsAsync(item.OrganizationId, item.Id, ct);
            var status = counts.Total > 0 && counts.Failed == counts.Total ? PerformanceAuditStatuses.Failed
                : counts.Failed > 0 ? PerformanceAuditStatuses.CompletedWithErrors : PerformanceAuditStatuses.Completed;
            await _repo.CompleteAsync(item.Id, status, counts.Total - counts.Pending, counts.Failed, _clock.UtcNow, ct);
            _logger.LogInformation("Performance audit {AuditId} for website {WebsiteId} {Status}: {Done} of {Total} measurement(s), {Failed} failed (attempt {Attempt})",
                item.Id, item.WebsiteId, status, counts.Total - counts.Pending, counts.Total, counts.Failed, item.AttemptCount);

            try
            {
                await GenerateInternalAsync(item.OrganizationId, item.WebsiteId, item.Id, null, ct);
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                // Recommendations can be generated again on demand; the audit itself is complete.
                _logger.LogError(ex, "Generating recommendations failed for performance audit {AuditId}", item.Id);
            }
        }
        catch (OperationCanceledException)
        {
            throw; // shutdown: the audit stays Running and is re-claimed after its lease expires
        }
        catch (Exception ex)
        {
            await HandleRunFailureAsync(item, ex);
        }
    }

    private async Task HandleRunFailureAsync(PerformanceWorkItem item, Exception ex)
    {
        var retry = item.AttemptCount < Math.Max(1, _options.MaxAttempts);
        _logger.LogError(ex, "Performance audit {AuditId} failed for website {WebsiteId} on attempt {Attempt} of {MaxAttempts}; {Outcome}",
            item.Id, item.WebsiteId, item.AttemptCount, _options.MaxAttempts, retry ? "it will be retried" : "giving up");
        try
        {
            if (retry) await _repo.RequeueAsync(item.Id, "TRANSIENT_FAILURE", CancellationToken.None);
            else await _repo.FailAsync(item.Id, "AUDIT_FAILED", _clock.UtcNow, CancellationToken.None);
        }
        catch (Exception inner)
        {
            _logger.LogError(inner, "Could not update performance audit {AuditId} after a failure", item.Id);
        }
    }

    /// <summary>Measures one page on one device. Always leaves the target in a terminal state (a page never stops the audit); retries timeouts, provider errors and rate limits.</summary>
    private async Task ProcessTargetAsync(PerformanceWorkItem item, PerformanceTargetRow target, CancellationToken ct)
    {
        var attempts = target.AttemptCount;
        try
        {
            if (!Enum.TryParse<PerformanceDevice>(target.Device, true, out var device)) device = PerformanceDevice.Unknown;

            PagePerformanceResult result;
            while (true)
            {
                attempts++;
                result = await _provider.MeasureAsync(target.PageUrl, device, ct);
                if (result.Failure is PerformanceProviderFailure.None or PerformanceProviderFailure.Disabled or PerformanceProviderFailure.InvalidUrl || attempts > _options.ProviderRetries) break;

                var wait = result.Failure == PerformanceProviderFailure.RateLimited ? _options.RateLimitBackoffSeconds * 1000 : Math.Max(0, _options.DelayBetweenCallsMs);
                _logger.LogWarning("Performance provider returned {Failure} for page {PageId} ({Device}); retrying after {WaitMs} ms (attempt {Attempt})", result.Failure, target.CrawlPageId, target.Device, wait, attempts);
                if (wait > 0) await Task.Delay(wait, ct);
            }

            if (result.Failure != PerformanceProviderFailure.None)
            {
                _logger.LogWarning("Performance measurement failed for page {PageId} ({Device}): {Failure}", target.CrawlPageId, target.Device, result.Failure);
                await _repo.CompleteTargetAsync(item.OrganizationId, target.Id, PerformanceTargetStatuses.Failed, ErrorCodeFor(result.Failure), null, null, null, attempts, ct);
                return;
            }

            var now = _clock.UtcNow;
            var metrics = BuildMetrics(target, device.ToString(), result);
            var hasLab = result.LabMetrics.Count > 0;
            var hasAny = metrics.Count > 0;
            var status = !hasAny ? PerformanceTargetStatuses.Unavailable : result.Score is not null && hasLab ? PerformanceTargetStatuses.Succeeded : PerformanceTargetStatuses.Partial;

            if (hasAny)
            {
                await _repo.SaveMetricsAsync(item.OrganizationId, item.WebsiteId, item.CrawlJobId, metrics, ct);
                var issues = PerformanceRuleCatalog.Analyze(item.Id, target.CrawlPageId, target.PageUrl, device.ToString(), result, now);
                if (issues.Count > 0) await _repo.SaveIssuesAsync(item.OrganizationId, item.WebsiteId, issues, ct);
            }

            var diagnostics = result.Diagnostics.Take(50).Select(d => new { d.AuditId, d.Title, d.DisplayValue, d.Score, d.SavingsMs, d.SavingsBytes });
            await _repo.CompleteTargetAsync(item.OrganizationId, target.Id, status, null, result.ProviderVersion, result.MeasuredAt, JsonSerializer.Serialize(diagnostics, Json), attempts, ct);
            if (hasAny) await _entitlements.RecordUsageAsync(item.OrganizationId, FeatureCodes.OnPagePerformancePages, 1, null, "Page performance measurement", ct);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Performance processing failed for page {PageId} ({Device}) of audit {AuditId} (website {WebsiteId})", target.CrawlPageId, target.Device, item.Id, item.WebsiteId);
            await _repo.CompleteTargetAsync(item.OrganizationId, target.Id, PerformanceTargetStatuses.Failed, "PROCESSING_ERROR", null, null, null, attempts, CancellationToken.None);
        }
    }

    private static string ErrorCodeFor(PerformanceProviderFailure failure) => failure switch
    {
        PerformanceProviderFailure.RateLimited => "PROVIDER_RATE_LIMITED",
        PerformanceProviderFailure.Timeout => "PROVIDER_TIMEOUT",
        PerformanceProviderFailure.Disabled => "PROVIDER_NOT_CONFIGURED",
        PerformanceProviderFailure.InvalidUrl => "URL_NOT_MEASURABLE",
        _ => "PROVIDER_UNAVAILABLE"
    };

    /// <summary>Metric rows for one provider response: the official score and lab metrics as Lab, CrUX metrics as Field. Only what the provider returned; nothing is filled in.</summary>
    private static List<PerformanceMetricInsert> BuildMetrics(PerformanceTargetRow target, string device, PagePerformanceResult r)
    {
        var rows = new List<PerformanceMetricInsert>();
        // DG-ON-012: origin-level (site-wide) CrUX rows get their own source, so they are never averaged, trended or compared together with page-level rows.
        var fieldSource = r.FieldIsOrigin ? PerformanceSources.Origin(r.Provider) : r.Provider;
        void Add(string type, ProviderMetric m) =>
            rows.Add(new PerformanceMetricInsert(target.AuditId, target.CrawlPageId, target.PageUrl, type, type == nameof(PerformanceMeasurementType.Field) ? fieldSource : r.Provider, r.ProviderVersion,
                device, m.Code, PerformanceClassifier.MetricName(m.Code), m.Value, m.Unit, PerformanceClassifier.RatingFor(m.Code, m.Value, m.ProviderRating), r.MeasuredAt, r.TestConditions));

        if (r.Score is { } score) Add(nameof(PerformanceMeasurementType.Lab), new ProviderMetric(PerformanceMetricCodes.Score, score, PerformanceClassifier.MetricUnit(PerformanceMetricCodes.Score), null));
        foreach (var m in r.LabMetrics) Add(nameof(PerformanceMeasurementType.Lab), m);
        foreach (var m in r.FieldMetrics) Add(nameof(PerformanceMeasurementType.Field), m);
        return rows;
    }

    // ---- reads ----

    public async Task<PerformanceAuditDto> GetAuditAsync(Guid organizationId, Guid websiteId, Guid auditId, CancellationToken ct = default)
    {
        await EnsureWebsiteAsync(organizationId, websiteId, ct);
        var row = await _repo.GetAuditAsync(organizationId, websiteId, auditId, ct) ?? throw new NotFoundException("Performance audit", auditId);
        var targets = await _repo.ListTargetStatusesAsync(organizationId, auditId, 500, ct);
        return ToAuditDto(row, targets.Select(ToTargetDto).ToList());
    }

    public async Task<IReadOnlyList<PerformanceAuditDto>> ListAuditsAsync(Guid organizationId, Guid websiteId, CancellationToken ct = default)
    {
        await EnsureWebsiteAsync(organizationId, websiteId, ct);
        var rows = await _repo.ListAuditsAsync(organizationId, websiteId, 50, ct);
        return rows.Select(r => ToAuditDto(r, Array.Empty<PerformanceAuditTargetDto>())).ToList();
    }

    /// <summary>Audit in the frontend's shape: Pending is shown as Queued and CompletedWithErrors as Partial; progress follows the measured targets.</summary>
    private static PerformanceAuditDto ToAuditDto(PerformanceAuditRow row, IReadOnlyList<PerformanceAuditTargetDto> targets)
    {
        var devices = row.Devices.Split(',', StringSplitOptions.RemoveEmptyEntries);
        var status = row.Status switch
        {
            PerformanceAuditStatuses.Pending => "Queued",
            PerformanceAuditStatuses.CompletedWithErrors => "Partial",
            var s => s
        };
        var finished = row.Status is PerformanceAuditStatuses.Completed or PerformanceAuditStatuses.CompletedWithErrors or PerformanceAuditStatuses.Failed;
        int? progress = row.TargetsTotal <= 0 ? null : finished ? 100 : Math.Min(100, row.TargetsDone * 100 / row.TargetsTotal);
        var failure = row.ErrorCode ?? (row.TargetsFailed > 0 ? $"{row.TargetsFailed} measurement(s) failed." : null);
        return new PerformanceAuditDto(row.Id, status, devices.Length == 1 ? devices[0] : "Both", row.RequestedAt, row.CompletedAt, progress, row.TargetsDone / Math.Max(1, devices.Length), failure,
            row.WebsiteId, row.CrawlJobId, row.Scope, row.Provider, row.TargetsTotal, row.TargetsDone, row.TargetsFailed, row.StartedAt, targets);
    }

    public async Task<PerformanceOverviewDto> GetOverviewAsync(Guid organizationId, Guid websiteId, Guid? auditId, CancellationToken ct = default)
    {
        await EnsureWebsiteAsync(organizationId, websiteId, ct);
        PerformanceAuditRow? audit;
        if (auditId.HasValue) audit = await _repo.GetAuditAsync(organizationId, websiteId, auditId.Value, ct) ?? throw new NotFoundException("Performance audit", auditId.Value);
        else audit = await _repo.GetLatestAuditAsync(organizationId, websiteId, ct);

        var summaries = await _repo.ListMetricSummaryAsync(organizationId, websiteId, auditId, ct);
        var last = await _repo.GetLastMeasuredAtAsync(organizationId, websiteId, null, auditId, ct);
        var trend = await _repo.ListScoreTrendAsync(organizationId, websiteId, 20, ct);
        decimal? Score(string device) => summaries.FirstOrDefault(s => s.MetricCode == PerformanceMetricCodes.Score && s.MeasurementType == nameof(PerformanceMeasurementType.Lab) && s.Device == device)?.Average;

        return new PerformanceOverviewDto(websiteId, audit?.Id, audit?.Status ?? "NotMeasured", audit?.Provider, last, IsStale(last), _provider.IsConfigured,
            await _repo.CountPagesMeasuredAsync(organizationId, websiteId, auditId, ct), Score("Mobile"), Score("Desktop"),
            summaries.Select(s => new PerformanceMetricSummaryDto(s.MeasurementType, s.Device, s.MetricCode, string.IsNullOrEmpty(s.MetricUnit) ? null : s.MetricUnit, s.Average, s.Samples, s.Good, s.NeedsImprovement, s.Poor)).ToList(),
            trend.Select(t => new PerformanceTrendPointDto(t.AuditId, t.MeasuredAt, t.Device, t.AverageScore)).ToList(),
            await _repo.CountIssuesAsync(organizationId, websiteId, null, audit?.Id, ct), await _repo.CountRecommendationsAsync(organizationId, websiteId, null, audit?.Id, ct));
    }

    /// <summary>Upper bound of trend rows read for the Core Web Vitals screen (3 vitals x device x Lab/Field x audits).</summary>
    private const int CwvTrendTake = 600;

    public async Task<PerformanceCwvDto> GetCoreWebVitalsAsync(Guid organizationId, Guid websiteId, PerformanceCwvFilter filter, CancellationToken ct = default)
    {
        await EnsureWebsiteAsync(organizationId, websiteId, ct);
        if (filter.AuditId is { } auditId) _ = await _repo.GetAuditAsync(organizationId, websiteId, auditId, ct) ?? throw new NotFoundException("Performance audit", auditId);
        if (filter.PageId is { } pageId) _ = await _repo.GetPageAsync(organizationId, websiteId, pageId, ct) ?? throw new NotFoundException("Page", pageId);
        var normalized = filter with
        {
            Device = PerformanceValidation.Canonical(filter.Device, PerformanceValidation.Devices),
            MeasurementType = PerformanceValidation.Canonical(filter.MeasurementType, PerformanceValidation.MeasurementTypes)
        };

        var cardRows = await _repo.ListCwvCardsAsync(organizationId, websiteId, normalized, ct);
        var trendRows = await _repo.ListCwvTrendAsync(organizationId, websiteId, normalized, CwvTrendTake, ct);

        var cards = PerformanceMetricCodes.Vitals.ToDictionary(code => code, code => ToCwvCard(code, cardRows));
        var trends = PerformanceMetricCodes.Vitals.ToDictionary(code => code, code => ToCwvSeries(trendRows.Where(r => r.MetricCode == code)));
        return new PerformanceCwvDto(websiteId, filter.AuditId, cards, trends);
    }

    // Mobile before Desktop, Lab before Field: the same headline order as the overview. A card shows one measurement (its device and Lab/Field type are in the payload); other combinations are in the trend.
    private static int DeviceRank(string device) => device switch { "Mobile" => 0, "Desktop" => 1, _ => 2 };
    private static int TypeRank(string type) => type == nameof(PerformanceMeasurementType.Lab) ? 0 : 1;

    private static PerformanceCwvCardDto ToCwvCard(string code, IReadOnlyList<PerformanceCwvCardRow> rows)
    {
        var row = rows.Where(r => r.MetricCode == code && r.Average is not null)
            .OrderBy(r => DeviceRank(r.Device)).ThenBy(r => TypeRank(r.MeasurementType)).ThenBy(r => r.Provider, StringComparer.Ordinal).FirstOrDefault();
        if (row?.Average is not { } value)
            return new PerformanceCwvCardDto(code, null, null, null, null, null, null, null, "No measurement is available for the selected filters.");
        return new PerformanceCwvCardDto(code, value, string.IsNullOrEmpty(row.MetricUnit) ? null : row.MetricUnit, PerformanceClassifier.Classify(code, value)?.ToString(),
            row.Provider, row.Device, row.MeasurementType, row.MeasuredAt, null);
    }

    // One line per device, Lab/Field type and provider: incompatible measurements are never combined into one series.
    private static IReadOnlyList<PerformanceCwvSeriesDto> ToCwvSeries(IEnumerable<PerformanceCwvTrendRow> rows) =>
        rows.GroupBy(r => (r.Device, r.MeasurementType, r.Provider))
            .OrderBy(g => DeviceRank(g.Key.Device)).ThenBy(g => TypeRank(g.Key.MeasurementType)).ThenBy(g => g.Key.Provider, StringComparer.Ordinal)
            .Select(g => new PerformanceCwvSeriesDto($"{g.Key.Device}|{g.Key.MeasurementType}|{g.Key.Provider}", $"{g.Key.Device} ({g.Key.MeasurementType}) {g.Key.Provider}",
                g.Key.Device, g.Key.MeasurementType, g.Key.Provider, g.Select(r => r.MetricUnit).FirstOrDefault(u => !string.IsNullOrEmpty(u)),
                g.OrderBy(r => r.MeasuredAt).Select(r => new PerformanceCwvPointDto(r.MeasuredAt, r.Average)).ToList()))
            .ToList();

    public async Task<PagedResult<PerformancePageListItemDto>> ListPagesAsync(Guid organizationId, Guid websiteId, PerformancePageFilter filter, int page, int pageSize, CancellationToken ct = default)
    {
        await EnsureWebsiteAsync(organizationId, websiteId, ct);
        var req = new PageRequest { Page = page, PageSize = pageSize };
        var normalized = filter with
        {
            Device = PerformanceValidation.Canonical(filter.Device, PerformanceValidation.Devices),
            MeasurementType = PerformanceValidation.Canonical(filter.MeasurementType, PerformanceValidation.MeasurementTypes),
            Rating = PerformanceValidation.Canonical(filter.Rating, PerformanceValidation.Ratings),
            Metric = PerformanceValidation.CanonicalMetric(filter.Metric),
            Source = PerformanceValidation.Canonical(filter.Source, PerformanceValidation.Sources),
            Search = string.IsNullOrWhiteSpace(filter.Search) ? null : filter.Search.Trim()
        };
        var (rows, total) = await _repo.ListPagesAsync(organizationId, websiteId, normalized, req.Offset, req.PageSize, ct);
        var items = rows.Select(r => new PerformancePageListItemDto(r.CrawlPageId, r.PageUrl, r.AuditId, r.Device, r.MeasurementType, r.Provider, r.MeasuredAt, IsStale(r.MeasuredAt), r.Score, r.Lcp, r.Inp, r.Cls,
            PerformanceClassifier.FromRank(r.RatingRank))).ToList();
        return new PagedResult<PerformancePageListItemDto>(items, req.Page, req.PageSize, total);
    }

    public async Task<PerformancePageDetailDto> GetPageAsync(Guid organizationId, Guid websiteId, Guid pageId, Guid? auditId, CancellationToken ct = default)
    {
        await EnsureWebsiteAsync(organizationId, websiteId, ct);
        var page = await _repo.GetPageAsync(organizationId, websiteId, pageId, ct) ?? throw new NotFoundException("Page", pageId);
        var latest = await _repo.ListLatestMetricsForPageAsync(organizationId, websiteId, pageId, auditId, ct);
        var effectiveAudit = auditId ?? latest.Select(m => (Guid?)m.AuditId).FirstOrDefault();

        // Explicit unavailable states: every expected metric of every device is listed, with a value only when the provider returned one.
        var metrics = new List<PerformanceMetricDto>();
        foreach (var device in PerformanceValidation.AuditDevices)
        {
            foreach (var type in PerformanceValidation.MeasurementTypes)
            {
                var codes = type == nameof(PerformanceMeasurementType.Lab) ? new[] { PerformanceMetricCodes.Score }.Concat(ExpectedMetrics).Concat(LabOnlyMetrics) : ExpectedMetrics;
                foreach (var code in codes)
                {
                    var row = latest.FirstOrDefault(m => m.Device == device && m.MeasurementType == type && m.MetricCode == code);
                    metrics.Add(row is null
                        ? new PerformanceMetricDto(code, PerformanceClassifier.MetricName(code), type, device, null, null, null, _provider.Name, null, null, false, false)
                        : ToMetricDto(row));
                }
            }
        }

        var statuses = effectiveAudit is { } a ? (await _repo.ListTargetStatusesAsync(organizationId, a, 500, ct)).Where(t => t.CrawlPageId == pageId).Select(ToTargetDto).ToList() : new List<PerformanceAuditTargetDto>();
        var last = latest.Count == 0 ? null : (DateTimeOffset?)latest.Max(m => m.MeasuredAt);
        return new PerformancePageDetailDto(pageId, page.Url, effectiveAudit, last, IsStale(last), metrics, await _repo.CountIssuesAsync(organizationId, websiteId, pageId, effectiveAudit, ct),
            await _repo.CountRecommendationsAsync(organizationId, websiteId, pageId, effectiveAudit, ct), statuses);
    }

    public async Task<PagedResult<PerformanceMetricDto>> ListPageMetricsAsync(Guid organizationId, Guid websiteId, Guid pageId, PerformanceMetricFilter filter, int page, int pageSize, CancellationToken ct = default)
    {
        await EnsureWebsiteAsync(organizationId, websiteId, ct);
        _ = await _repo.GetPageAsync(organizationId, websiteId, pageId, ct) ?? throw new NotFoundException("Page", pageId);
        var req = new PageRequest { Page = page, PageSize = pageSize };
        var normalized = filter with
        {
            Device = PerformanceValidation.Canonical(filter.Device, PerformanceValidation.Devices),
            MeasurementType = PerformanceValidation.Canonical(filter.MeasurementType, PerformanceValidation.MeasurementTypes),
            Metric = PerformanceValidation.CanonicalMetric(filter.Metric)
        };
        var (rows, total) = await _repo.ListMetricHistoryAsync(organizationId, websiteId, pageId, normalized, req.Offset, req.PageSize, ct);
        return new PagedResult<PerformanceMetricDto>(rows.Select(ToMetricDto).ToList(), req.Page, req.PageSize, total);
    }

    public async Task<PagedResult<PerformanceIssueDto>> ListPageIssuesAsync(Guid organizationId, Guid websiteId, Guid pageId, Guid? auditId, int page, int pageSize, CancellationToken ct = default)
    {
        await EnsureWebsiteAsync(organizationId, websiteId, ct);
        _ = await _repo.GetPageAsync(organizationId, websiteId, pageId, ct) ?? throw new NotFoundException("Page", pageId);
        var req = new PageRequest { Page = page, PageSize = pageSize };
        var (rows, total) = await _repo.ListIssuesAsync(organizationId, websiteId, pageId, auditId, req.Offset, req.PageSize, ct);
        return new PagedResult<PerformanceIssueDto>(rows.Select(ToIssueDto).ToList(), req.Page, req.PageSize, total);
    }

    public async Task<PagedResult<PerformanceRecommendationDto>> ListRecommendationsAsync(Guid organizationId, Guid websiteId, PerformanceRecommendationFilter filter, int page, int pageSize, CancellationToken ct = default)
    {
        await EnsureWebsiteAsync(organizationId, websiteId, ct);
        var req = new PageRequest { Page = page, PageSize = pageSize };
        var normalized = filter with
        {
            Category = PerformanceValidation.Canonical(filter.Category, PerformanceValidation.Categories),
            Priority = PerformanceValidation.Canonical(filter.Priority, PerformanceValidation.Priorities),
            Status = PerformanceValidation.Canonical(filter.Status, PerformanceValidation.RecommendationStatuses),
            Metric = PerformanceValidation.CanonicalMetric(filter.Metric),
            Source = PerformanceValidation.Canonical(filter.Source, PerformanceValidation.RecommendationSources),
            Search = string.IsNullOrWhiteSpace(filter.Search) ? null : filter.Search.Trim()
        };
        var (rows, total) = await _repo.ListRecommendationsAsync(organizationId, websiteId, normalized, req.Offset, req.PageSize, ct);
        return new PagedResult<PerformanceRecommendationDto>(rows.Select(ToRecommendationDto).ToList(), req.Page, req.PageSize, total);
    }

    public async Task<PerformanceRecommendationDto> GetRecommendationAsync(Guid organizationId, Guid websiteId, Guid recommendationId, CancellationToken ct = default)
    {
        await EnsureWebsiteAsync(organizationId, websiteId, ct);
        var row = await _repo.GetRecommendationAsync(organizationId, websiteId, recommendationId, ct) ?? throw new NotFoundException("Recommendation", recommendationId);
        return ToRecommendationDto(row);
    }

    // ---- recommendations ----

    public async Task<PerformanceGenerateResultDto> GenerateRecommendationsAsync(Guid organizationId, Guid websiteId, Guid auditId, Guid? pageId, CancellationToken ct = default)
    {
        await EnsureWebsiteAsync(organizationId, websiteId, ct);
        var audit = await _repo.GetAuditAsync(organizationId, websiteId, auditId, ct) ?? throw new NotFoundException("Performance audit", auditId);
        if (audit.Status is PerformanceAuditStatuses.Pending or PerformanceAuditStatuses.Running) throw new ConflictException("The performance audit is still running.");
        if (pageId.HasValue) _ = await _repo.GetPageAsync(organizationId, websiteId, pageId.Value, ct) ?? throw new NotFoundException("Page", pageId.Value);
        return await GenerateInternalAsync(organizationId, websiteId, auditId, pageId, ct);
    }

    private async Task<PerformanceGenerateResultDto> GenerateInternalAsync(Guid organizationId, Guid websiteId, Guid auditId, Guid? pageId, CancellationToken ct)
    {
        // Strongest provider estimate first: when the same rule fires on Mobile and Desktop, the stronger evidence becomes the single recommendation.
        var issues = await _repo.ListAuditIssuesAsync(organizationId, websiteId, auditId, pageId, ct);
        int created = 0, existing = 0;
        var now = _clock.UtcNow;
        foreach (var issue in issues)
        {
            var rule = PerformanceRuleCatalog.Find(issue.RuleCode);
            if (rule is null) continue; // metric-level issues carry no recommendation template

            var insert = new PerformanceRecommendationInsert(websiteId, auditId, issue.CrawlPageId, issue.PageUrl, issue.Id, rule.Metric ?? issue.MetricCode, rule.Category, rule.Code, rule.Name,
                rule.Description, rule.Action, PerformanceRuleCatalog.PriorityFor(issue.Severity), rule.Effort, issue.SavingsMs, issue.SavingsBytes, Fingerprint(auditId, issue.CrawlPageId, rule.Code));
            if (await _repo.TryAddRecommendationAsync(organizationId, insert, now, ct)) created++;
            else existing++;
        }

        _logger.LogInformation("Performance recommendations for audit {AuditId} (website {WebsiteId}): {Created} created, {Existing} already existed", auditId, websiteId, created, existing);
        return new PerformanceGenerateResultDto(auditId, created, existing, issues.Count);
    }

    internal static string Fingerprint(Guid auditId, Guid pageId, string ruleCode) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes($"perf|{auditId:N}|{pageId:N}|{ruleCode}")));

    public async Task<PerformanceExplainDto> ExplainRecommendationAsync(Guid organizationId, Guid userId, Guid websiteId, Guid recommendationId, CancellationToken ct = default)
    {
        await EnsureWebsiteAsync(organizationId, websiteId, ct);
        var rec = await _repo.GetRecommendationAsync(organizationId, websiteId, recommendationId, ct) ?? throw new NotFoundException("Recommendation", recommendationId);

        // A stored explanation is returned without calling the model again or charging again.
        var stored = ReadExplanation(rec.AiExplanationJson);
        if (stored is not null) return new PerformanceExplainDto(rec.Id, stored, true, true, 0, PerformanceAiGuidance.Notice);

        var credits = Math.Max(1, _options.ExplainCredits);
        await _entitlements.EnsureWithinLimitAsync(organizationId, FeatureCodes.OnPageAiCredits, credits, ct);

        var issues = await _repo.ListAuditIssuesAsync(organizationId, websiteId, rec.AuditId, rec.CrawlPageId, ct);
        var evidence = issues.Where(i => i.Id == rec.IssueId).SelectMany(i => PerformanceAiGuidance.EvidenceLines(i.EvidenceJson)).ToList();
        var context = new PerformancePromptContext(rec.PageUrl, rec.MetricCode, rec.Category, rec.Title, rec.Description, rec.SuggestedAction, evidence);
        var response = await _ai.CompleteAsync(new RecommendationAiRequest(PerformanceAiGuidance.BuildSystemPrompt(), PerformanceAiGuidance.BuildUserPrompt(context), null, 0.3, "Performance"), ct);
        if (response.Failure != AiFailure.None)
        {
            _logger.LogWarning("AI performance explanation failed: {Failure}", response.Failure);
            throw response.Failure switch
            {
                AiFailure.Disabled => (DomainException)new ExternalServiceException("AI assistance is not configured."),
                AiFailure.RateLimited => new ServiceBusyException("The AI provider is rate limiting requests. Try again shortly."),
                _ => new ExternalServiceException("The AI provider is unavailable. Try again shortly.")
            };
        }

        var (explanation, error) = PerformanceAiGuidance.Validate(response.Content, _options.MaxAiOutputChars);
        if (explanation is null)
        {
            _logger.LogWarning("AI performance explanation produced unusable output: {Reason}", error);
            throw new ExternalServiceException("The AI response could not be used. Try again.");
        }

        if (!await _repo.TrySetAiExplanationAsync(organizationId, rec.Id, JsonSerializer.Serialize(explanation, Json), _clock.UtcNow, ct))
        {
            // A concurrent request stored its explanation first: return that one and do not charge twice.
            var winner = await _repo.GetRecommendationAsync(organizationId, websiteId, rec.Id, ct);
            var winning = ReadExplanation(winner?.AiExplanationJson) ?? explanation;
            return new PerformanceExplainDto(rec.Id, winning, true, true, 0, PerformanceAiGuidance.Notice);
        }

        await _entitlements.RecordUsageAsync(organizationId, FeatureCodes.OnPageAiCredits, credits, userId, "AI performance explanation", ct);
        return new PerformanceExplainDto(rec.Id, explanation, true, false, credits, PerformanceAiGuidance.Notice);
    }

    // ---- mapping and helpers ----

    private async Task EnsureWebsiteAsync(Guid organizationId, Guid websiteId, CancellationToken ct) =>
        _ = await _websites.GetAsync(organizationId, websiteId, ct) ?? throw new NotFoundException("Website", websiteId);

    private bool IsStale(DateTimeOffset? measuredAt) => measuredAt is { } m && m < _clock.UtcNow - TimeSpan.FromDays(Math.Max(1, _options.StaleAfterDays));

    private PerformanceMetricDto ToMetricDto(PerformanceMetricRow r) =>
        new(r.MetricCode, r.MetricName, r.MeasurementType, r.Device, r.MetricValue, string.IsNullOrEmpty(r.MetricUnit) ? null : r.MetricUnit, r.Rating, r.Provider, r.ProviderVersion, r.MeasuredAt, IsStale(r.MeasuredAt), true);

    private static PerformanceAuditTargetDto ToTargetDto(PerformanceTargetStatusRow t) => new(t.CrawlPageId, t.PageUrl, t.Device, t.Status, t.ErrorCode, t.MeasuredAt);

    private static PerformanceIssueDto ToIssueDto(PerformanceIssueRow r) =>
        new(r.Id, r.AuditId, r.CrawlPageId, r.PageUrl, r.Device, r.RuleCode, r.Title, r.Kind, r.MetricCode, r.Severity, r.Source, r.EvidenceJson, r.SavingsMs, r.SavingsBytes, r.DetectedAt);

    private static PerformanceRecommendationDto ToRecommendationDto(PerformanceRecommendationRow r) =>
        new(r.Id, r.WebsiteId, r.AuditId, r.CrawlPageId, r.PageUrl, r.IssueId, r.MetricCode, r.Category, r.RuleCode, r.Title, r.Description, r.SuggestedAction, r.Priority, r.Effort, r.EstimatedSavingsMs,
            r.EstimatedSavingsBytes, r.EstimatedSavingsMs is > 0 || r.EstimatedSavingsBytes is > 0 ? EstimateNote : UnavailableNote, r.Source, r.Status, ReadExplanation(r.AiExplanationJson), r.CreatedAt, r.UpdatedAt);

    private static PerformanceExplanationDto? ReadExplanation(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return null;
        try { return JsonSerializer.Deserialize<PerformanceExplanationDto>(json, Json); }
        catch (JsonException) { return null; }
    }

    private static ValidationException Invalid(string field, string message) => new(new Dictionary<string, string[]> { [field] = new[] { message } });
}

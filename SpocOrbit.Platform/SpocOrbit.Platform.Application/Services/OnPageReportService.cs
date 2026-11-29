using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.OnPageReports;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Application.Ports.Out;
using SpocOrbit.Platform.Application.Seo.Reports;
using SpocOrbit.Platform.Domain.Abstractions;
using SpocOrbit.Platform.Domain.Constants;
using SpocOrbit.Platform.Domain.Enum;
using SpocOrbit.Platform.Domain.Exceptions;

namespace SpocOrbit.Platform.Application.Services;

/// <summary>
/// DG-ON-014 Flow 1: configuration validation, idempotent report creation, status, preview, section retrieval, history and background generation.
/// Reports are generated from the existing On-Page services through <see cref="IOnPageReportDataService"/>; PDF/CSV come from one data model.
/// Creation is plan-limited (<see cref="FeatureCodes.OnPageReportsPerMonth"/>): checked before, recorded after, compensated when generation fails.
/// </summary>
public sealed class OnPageReportService : IOnPageReportService
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private readonly IOnPageReportRepository _reports;
    private readonly IOnPageReportDataService _data;
    private readonly IWebsiteRepository _websites;
    private readonly IAuditHistoryService _history;
    private readonly IEntitlementService _entitlements;
    private readonly IReportPdfRenderer _pdf;
    private readonly IClock _clock;
    private readonly IOnPageReportNotifier? _notifier;
    private readonly ILogger<OnPageReportService> _logger;

    public OnPageReportService(IOnPageReportRepository reports, IOnPageReportDataService data, IWebsiteRepository websites, IAuditHistoryService history,
        IEntitlementService entitlements, IReportPdfRenderer pdf, IClock clock, ILogger<OnPageReportService> logger, IOnPageReportNotifier? notifier = null)
    {
        _reports = reports;
        _data = data;
        _websites = websites;
        _history = history;
        _entitlements = entitlements;
        _pdf = pdf;
        _clock = clock;
        _logger = logger;
        _notifier = notifier;
    }

    // ---------------- configuration ----------------

    public async Task<IReadOnlyList<OnPageReportTypeDto>> ListTypesAsync(Guid organizationId, CancellationToken ct = default) =>
        await _entitlements.IsFeatureEnabledAsync(organizationId, FeatureCodes.OnPageReportsPerMonth, ct)
            ? OnPageReportCatalog.ListTypes()
            : Array.Empty<OnPageReportTypeDto>();

    public async Task<OnPageReportConfigurationDto> GetConfigurationAsync(Guid organizationId, CancellationToken ct = default)
    {
        var entitled = await _entitlements.IsFeatureEnabledAsync(organizationId, FeatureCodes.OnPageReportsPerMonth, ct);
        return new OnPageReportConfigurationDto(entitled,
            entitled ? OnPageReportCatalog.ListSections() : Array.Empty<OnPageReportSectionOptionDto>(),
            entitled ? OnPageReportCatalog.ListFormats() : Array.Empty<string>(),
            OnPageReportRules.Severities, OnPageReportRules.MaxSectionRows, OnPageReportRules.RetentionDays);
    }

    private sealed record Resolved(OnPageReportType Type, OnPageReportFormat Format, IReadOnlyList<OnPageReportSection> Sections, AuditSnapshotInfo Audit, List<string> Warnings);
    private sealed record AuditSnapshotInfo(Guid SnapshotId, Guid CrawlJobId, string RuleSetVersion, int TotalIssues);

    private static ValidationException Invalid(string field, string message) =>
        new(new Dictionary<string, string[]> { [field] = new[] { message } });

    private async Task<Resolved> ResolveAsync(Guid organizationId, OnPageReportConfig config, CancellationToken ct)
    {
        if (!OnPageReportRules.TryParseType(config.ReportType, out var type)) throw Invalid("reportType", "Choose a supported report type.");
        if (!OnPageReportRules.TryParseFormat(config.Format, out var format) || !OnPageReportCatalog.IsFormatSupported(type, format))
        {
            throw Invalid("format", "The export format is not supported for this report type.");
        }
        if (config.DateFrom is { } from && config.DateTo is { } to && from > to) throw Invalid("dateTo", "'From' must be before 'To'.");

        var (sections, error) = OnPageReportCatalog.ResolveSections(type, config.Sections);
        if (sections is null) throw Invalid("sections", error!);

        // Plan entitlement (402 when disabled or the monthly limit is reached). Nothing is recorded here.
        await _entitlements.EnsureWithinLimitAsync(organizationId, FeatureCodes.OnPageReportsPerMonth, 1, ct);

        _ = await _websites.GetAsync(organizationId, config.WebsiteId, ct) ?? throw new NotFoundException("Website", config.WebsiteId);

        // Tenant, website and audit ownership: a snapshot of another tenant or website is not found.
        var snapshot = await _history.GetSnapshotAsync(organizationId, config.WebsiteId, config.AuditRunId, ct);
        if (!string.Equals(snapshot.Audit.AuditStatus, "Completed", StringComparison.OrdinalIgnoreCase))
        {
            throw Invalid("auditRunId", "Only completed audits can be used for a report.");
        }

        var warnings = new List<string>();
        if (snapshot.Audit.TotalIssues > OnPageReportRules.MaxSectionRows)
        {
            warnings.Add($"The audit has {snapshot.Audit.TotalIssues} issues; each section includes at most {OnPageReportRules.MaxSectionRows} rows and is marked partial.");
        }

        return new Resolved(type, format, sections,
            new AuditSnapshotInfo(snapshot.Audit.SnapshotId, snapshot.Audit.AuditId, snapshot.Audit.RuleSetVersion ?? "unknown", snapshot.Audit.TotalIssues), warnings);
    }

    public async Task<OnPageReportValidationDto> ValidateAsync(Guid organizationId, OnPageReportConfig config, CancellationToken ct = default)
    {
        var r = await ResolveAsync(organizationId, config, ct);
        return new OnPageReportValidationDto(true, r.Type.ToString(), r.Sections.Select(OnPageReportRules.SectionKey).ToList(), r.Format.ToString(),
            r.Audit.SnapshotId, r.Audit.CrawlJobId, r.Audit.RuleSetVersion, r.Warnings);
    }

    // ---------------- create ----------------

    public async Task<OnPageReportDto> CreateAsync(Guid organizationId, Guid userId, OnPageReportConfig config, string? idempotencyKey, CancellationToken ct = default)
    {
        var key = string.IsNullOrWhiteSpace(idempotencyKey) ? null : idempotencyKey.Trim();
        if (key is { Length: > OnPageReportRules.MaxIdempotencyKeyLength }) throw Invalid("idempotencyKey", "The idempotency key is too long.");

        if (key is not null)
        {
            var existing = await _reports.GetByIdempotencyKeyAsync(organizationId, userId, key, ct);
            if (existing is not null) return ToDto(existing);
        }

        var r = await ResolveAsync(organizationId, config, ct);
        var now = _clock.UtcNow;
        var sections = r.Sections.Select(OnPageReportRules.SectionKey).ToList();
        var stored = new OnPageReportStoredConfig(OnPageReportRules.ReportSchemaVersion, r.Type.ToString(), sections, r.Format.ToString(),
            config.DateFrom, config.DateTo, Clean(config.PageScope), Clean(config.Severity), Clean(config.Category));
        var name = string.IsNullOrWhiteSpace(config.Name) ? OnPageReportCatalog.TypeName(r.Type) : config.Name.Trim();

        var id = Guid.NewGuid();
        var inserted = await _reports.TryInsertAsync(new NewOnPageReport(id, organizationId, config.WebsiteId, r.Audit.SnapshotId, r.Audit.CrawlJobId, name,
            r.Type.ToString(), r.Format.ToString(), JsonSerializer.Serialize(stored, Json), JsonSerializer.Serialize(sections, Json), key, userId, now,
            OnPageReportHistory.Append(null, OnPageReportStatus.Queued, now, "Report requested")), ct);

        if (!inserted)
        {
            // Lost a race with the same idempotency key: return the winner, never meter twice.
            var winner = await _reports.GetByIdempotencyKeyAsync(organizationId, userId, key!, ct) ?? throw new ConflictException("The report request could not be saved. Try again.");
            return ToDto(winner);
        }

        await _entitlements.RecordUsageAsync(organizationId, FeatureCodes.OnPageReportsPerMonth, 1, userId, "On-Page report requested", ct);
        _logger.LogInformation("On-Page report {ReportId} queued for website {WebsiteId}, audit {AuditRunId} ({Type}, {Format}, {SectionCount} sections)",
            id, config.WebsiteId, r.Audit.SnapshotId, r.Type, r.Format, sections.Count);

        return ToDto(await _reports.GetAsync(organizationId, id, ct) ?? throw new NotFoundException("OnPageReport", id));
    }

    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    // ---------------- reads ----------------

    public async Task<OnPageReportDto> CancelAsync(Guid organizationId, Guid reportId, CancellationToken ct = default)
    {
        var row = await RequireAsync(organizationId, reportId, ct);
        if (!Enum.TryParse<OnPageReportStatus>(row.Status, out var status)) throw new ConflictException("The report is in an unknown state.");
        if (status == OnPageReportStatus.Cancelled) return ToDto(row);
        if (!OnPageReportStateMachine.CanTransition(status, OnPageReportStatus.Cancelled)) throw new ConflictException("Only a queued or running report can be cancelled.");

        var now = _clock.UtcNow;
        var history = OnPageReportHistory.Append(row.StatusHistoryJson, OnPageReportStatus.Cancelled, now, "Cancelled by user");
        // Compare-and-set from the state we read: the worker may have moved the report on (or finished it) in the meantime.
        var cancelled = await _reports.TransitionAsync(row.Id, row.Status, nameof(OnPageReportStatus.Cancelled), 100, history, null, now, ct);
        var current = await RequireAsync(organizationId, reportId, ct);
        if (!cancelled)
        {
            if (current.Status == nameof(OnPageReportStatus.Cancelled)) return ToDto(current);
            throw new ConflictException("The report is no longer running and cannot be cancelled.");
        }

        await CompensateAsync(row, ct);
        _logger.LogInformation("On-Page report {ReportId} cancelled by user", reportId);
        return ToDto(current);
    }

    public async Task<OnPageReportOverviewDto> GetOverviewAsync(Guid organizationId, Guid? websiteId, DateTimeOffset? from, DateTimeOffset? to, CancellationToken ct = default)
    {
        if (websiteId is { } id) _ = await _websites.GetAsync(organizationId, id, ct) ?? throw new NotFoundException("Website", id);
        var row = await _reports.GetOverviewAsync(organizationId, websiteId, from, to, ct);
        return new OnPageReportOverviewDto(row.TotalReports, row.Completed, row.InProgress, row.Failed, row.Cancelled, row.Downloads);
    }

    public async Task<PagedResult<OnPageReportDto>> ListAsync(Guid organizationId, OnPageReportListFilter filter, CancellationToken ct = default)
    {
        var page = await _reports.ListAsync(organizationId, filter, ct);
        return new PagedResult<OnPageReportDto>(page.Items.Select(ToDto).ToList(), filter.Page, filter.PageSize, page.Total);
    }

    public async Task<OnPageReportDto> GetAsync(Guid organizationId, Guid reportId, CancellationToken ct = default) =>
        ToDto(await RequireAsync(organizationId, reportId, ct));

    public async Task<OnPageReportStatusDto> GetStatusAsync(Guid organizationId, Guid reportId, CancellationToken ct = default)
    {
        var r = await RequireAsync(organizationId, reportId, ct);
        var sections = JsonSerializer.Deserialize<List<string>>(r.SectionsJson, Json) ?? new List<string>();
        var estimate = OnPageReportEstimates.ReportSeconds(sections.Count, string.Equals(r.ExportFormat, nameof(OnPageReportFormat.Pdf), StringComparison.OrdinalIgnoreCase));
        return new OnPageReportStatusDto(r.Id, r.Status, r.ProgressPercent, r.RequestedAt, r.StartedAt, r.CompletedAt, r.Error, r.AttemptCount,
            OnPageReportHistory.Parse(r.StatusHistoryJson), estimate);
    }

    public async Task<OnPageReportDataDto> GetPreviewAsync(Guid organizationId, Guid reportId, CancellationToken ct = default)
    {
        var r = await RequireAsync(organizationId, reportId, ct);
        return await _data.BuildAsync(r, ParseConfig(r), ct);
    }

    public async Task<OnPageReportSectionDto> GetSectionAsync(Guid organizationId, Guid reportId, string sectionKey, CancellationToken ct = default)
    {
        var r = await RequireAsync(organizationId, reportId, ct);
        var config = ParseConfig(r);
        if (!OnPageReportRules.TryParseSection(sectionKey, out var section)
            || !config.Sections.Contains(OnPageReportRules.SectionKey(section), StringComparer.Ordinal))
        {
            throw new NotFoundException("ReportSection", sectionKey);
        }
        return await _data.BuildSectionAsync(r, config, section, ct);
    }

    private async Task<OnPageReportRow> RequireAsync(Guid organizationId, Guid reportId, CancellationToken ct) =>
        await _reports.GetAsync(organizationId, reportId, ct) ?? throw new NotFoundException("OnPageReport", reportId);

    private static OnPageReportStoredConfig ParseConfig(OnPageReportRow r) =>
        JsonSerializer.Deserialize<OnPageReportStoredConfig>(r.ConfigJson, Json)
        ?? throw new InvalidOperationException("The stored report configuration is invalid.");

    private static OnPageReportDto ToDto(OnPageReportRow r)
    {
        var sections = JsonSerializer.Deserialize<List<string>>(r.SectionsJson, Json) ?? new List<string>();
        var file = r.HasFile && r.FileName is not null
            ? new OnPageReportFileDto(r.FileName, r.ContentType ?? "application/octet-stream", r.SizeBytes ?? 0, r.ExpiresAt)
            : null;
        return new OnPageReportDto(r.Id, r.WebsiteId, r.Name, r.ReportType, r.AuditSnapshotId, r.ExportFormat, r.Status, r.ProgressPercent, r.RequestedAt,
            r.StartedAt, r.CompletedAt, r.RequestedBy, r.RequestedByName, sections, file, r.Error);
    }

    // ---------------- generation (worker) ----------------

    public async Task<int> ProcessPendingAsync(TimeSpan lease, int batchSize, CancellationToken ct = default)
    {
        var now = _clock.UtcNow;

        foreach (var stuck in await _reports.FailExhaustedAsync(now, OnPageReportRules.MaxAttempts, ct))
        {
            _logger.LogWarning("On-Page report {ReportId} failed after {Attempts} attempts", stuck.Id, stuck.AttemptCount);
            await CompensateAsync(stuck, ct);
        }

        var processed = 0;
        while (processed < Math.Max(1, batchSize) && !ct.IsCancellationRequested)
        {
            var claimed = await _reports.TryClaimNextAsync(_clock.UtcNow, lease, OnPageReportRules.MaxAttempts, ct);
            if (claimed is null) break;
            await GenerateAsync(claimed, ct);
            processed++;
        }

        var removed = await _reports.DeleteExpiredFilesAsync(_clock.UtcNow, ct);
        if (removed > 0) _logger.LogInformation("On-Page report retention removed {Count} expired file(s)", removed);
        return processed;
    }

    private async Task GenerateAsync(OnPageReportRow row, CancellationToken ct)
    {
        var current = OnPageReportStatus.Processing;
        var history = row.StatusHistoryJson;
        try
        {
            history = OnPageReportHistory.Append(history, OnPageReportStatus.Processing, _clock.UtcNow, $"Generation started (attempt {row.AttemptCount})");
            await _reports.TransitionAsync(row.Id, nameof(OnPageReportStatus.Processing), nameof(OnPageReportStatus.Processing), 10, history, null, _clock.UtcNow, ct);

            var config = ParseConfig(row);
            var data = await _data.BuildAsync(row, config, ct);

            Guard(current, OnPageReportStatus.Finalizing);
            history = OnPageReportHistory.Append(history, OnPageReportStatus.Finalizing, _clock.UtcNow, data.IsPartial ? "Some sections are partial or unavailable" : null);
            if (!await _reports.TransitionAsync(row.Id, nameof(OnPageReportStatus.Processing), nameof(OnPageReportStatus.Finalizing), 80, history, null, _clock.UtcNow, ct))
            {
                _logger.LogInformation("On-Page report {ReportId} left Processing (cancelled or reclaimed); skipping", row.Id);
                return;
            }
            current = OnPageReportStatus.Finalizing;

            var isPdf = string.Equals(row.ExportFormat, nameof(OnPageReportFormat.Pdf), StringComparison.OrdinalIgnoreCase);
            var bytes = isPdf
                ? await _pdf.RenderAsync(OnPageReportWriter.ToHtml(data), ct)
                : Encoding.UTF8.GetBytes(OnPageReportWriter.ToCsv(data));
            if (bytes.Length > OnPageReportRules.MaxFileBytes)
            {
                throw new ValidationException(new Dictionary<string, string[]> { ["report"] = new[] { "The generated report is larger than the allowed file size. Select fewer sections." } });
            }

            var now = _clock.UtcNow;
            Guard(current, OnPageReportStatus.Completed);
            history = OnPageReportHistory.Append(history, OnPageReportStatus.Completed, now, null);
            var file = new OnPageReportFile(FileName(row, isPdf, now), isPdf ? "application/pdf" : "text/csv; charset=utf-8", bytes,
                Convert.ToHexString(SHA256.HashData(bytes)));
            await _reports.CompleteAsync(row.Id, history, file, now.AddDays(OnPageReportRules.RetentionDays), now, ct);
            await NotifyAsync(row, succeeded: true);
            _logger.LogInformation("On-Page report {ReportId} completed ({Size} bytes, partial: {Partial})", row.Id, bytes.Length, data.IsPartial);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw; // shutting down: the lease expires and the report is reclaimed
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "On-Page report {ReportId} generation failed", row.Id);
            var message = ex is DomainException ? ex.Message : "Report generation failed. Try again or contact support.";
            history = OnPageReportHistory.Append(history, OnPageReportStatus.Failed, _clock.UtcNow, message);
            if (await _reports.TransitionAsync(row.Id, current.ToString(), nameof(OnPageReportStatus.Failed), 100, history, Truncate(message, 1000), _clock.UtcNow, CancellationToken.None))
            {
                await CompensateAsync(row, CancellationToken.None);
                await NotifyAsync(row, succeeded: false);
            }
        }
    }

    /// <summary>"Notify me when ready": best effort, never throws into generation.</summary>
    private async Task NotifyAsync(OnPageReportRow row, bool succeeded)
    {
        if (_notifier is null) return;
        try
        {
            await _notifier.NotifyReportFinishedAsync(row.OrganizationId, row.WebsiteId, row.Id, row.Name, row.RequestedBy, succeeded, CancellationToken.None);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Notification for On-Page report {ReportId} failed", row.Id);
        }
    }

    private static void Guard(OnPageReportStatus from, OnPageReportStatus to)
    {
        if (!OnPageReportStateMachine.CanTransition(from, to))
        {
            throw new ConflictException($"A report cannot move from {from} to {to}.");
        }
    }

    /// <summary>A failed generation does not consume the plan allowance: the usage recorded at creation is reversed.</summary>
    private async Task CompensateAsync(OnPageReportRow row, CancellationToken ct)
    {
        try
        {
            await _entitlements.RecordUsageAsync(row.OrganizationId, FeatureCodes.OnPageReportsPerMonth, -1, row.RequestedBy, "On-Page report failed (compensation)", ct);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Usage compensation failed for On-Page report {ReportId}", row.Id);
        }
    }

    private static string Truncate(string value, int max) => value.Length <= max ? value : value[..max];

    private static string FileName(OnPageReportRow row, bool pdf, DateTimeOffset now)
    {
        var slug = new string(row.Name.ToLowerInvariant().Select(c => char.IsAsciiLetterOrDigit(c) ? c : '-').ToArray()).Trim('-');
        if (slug.Length > 50) slug = slug[..50].Trim('-');
        if (slug.Length == 0) slug = "report";
        return $"onpage-{slug}-{now:yyyyMMdd}.{(pdf ? "pdf" : "csv")}";
    }
}

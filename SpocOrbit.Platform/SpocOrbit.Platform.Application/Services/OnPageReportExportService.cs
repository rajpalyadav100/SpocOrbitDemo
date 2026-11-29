using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using SpocOrbit.Platform.Application.Configuration;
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
/// DG-ON-014 Flow 2: export jobs for On-Page reports. A request is validated and queued (idempotent, no duplicate active export, plan-limited:
/// checked before, recorded after, reversed when the export fails or is cancelled). The existing report worker generates the file from the report's
/// pinned audit through <see cref="IOnPageReportDataService"/> (PDF executive summary or one CSV dataset). Only transient failures are retried; permanent ones
/// fail at once. Downloads run every ownership, status, expiry and integrity check server-side. Retention only ever removes file bytes.
/// </summary>
public sealed class OnPageReportExportService : IOnPageReportExportService
{
    private const string ExpiredMessage = "This export has expired and is no longer available.";
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private readonly IOnPageReportExportRepository _exports;
    private readonly IOnPageReportRepository _reports;
    private readonly IOnPageReportDataService _data;
    private readonly IWebsiteRepository _websites;
    private readonly IEntitlementService _entitlements;
    private readonly IReportPdfRenderer _pdf;
    private readonly IClock _clock;
    private readonly OnPageReportExportOptions _options;
    private readonly IOnPageReportNotifier? _notifier;
    private readonly ILogger<OnPageReportExportService> _logger;

    public OnPageReportExportService(IOnPageReportExportRepository exports, IOnPageReportRepository reports, IOnPageReportDataService data, IWebsiteRepository websites,
        IEntitlementService entitlements, IReportPdfRenderer pdf, IClock clock, OnPageReportExportOptions options, ILogger<OnPageReportExportService> logger, IOnPageReportNotifier? notifier = null)
    {
        _exports = exports;
        _reports = reports;
        _data = data;
        _websites = websites;
        _entitlements = entitlements;
        _pdf = pdf;
        _clock = clock;
        _options = options;
        _logger = logger;
        _notifier = notifier;
    }

    private static ValidationException Invalid(string field, string message) =>
        new(new Dictionary<string, string[]> { [field] = new[] { message } });

    // ---------------- request / retry ----------------

    public async Task<OnPageExportDto> RequestAsync(Guid organizationId, Guid userId, OnPageExportRequestInput input, string? idempotencyKey, CancellationToken ct = default)
    {
        var key = string.IsNullOrWhiteSpace(idempotencyKey) ? null : idempotencyKey.Trim();
        if (key is { Length: > OnPageReportRules.MaxIdempotencyKeyLength }) throw Invalid("idempotencyKey", "The idempotency key is too long.");

        if (key is not null)
        {
            var existing = await _exports.GetByIdempotencyKeyAsync(organizationId, userId, key, ct);
            if (existing is not null) return ToDto(existing);
        }

        var report = await _reports.GetAsync(organizationId, input.ReportId, ct) ?? throw new NotFoundException("OnPageReport", input.ReportId);
        if (!OnPageReportRules.TryParseFormat(input.Format, out var format)) throw Invalid("format", "Choose a supported export format (Pdf or Csv).");
        var dataset = ResolveDataset(report, format, input);
        return await QueueAsync(organizationId, userId, report, format, dataset, key, ct);
    }

    public async Task<OnPageExportDto> RetryAsync(Guid organizationId, Guid userId, Guid exportId, CancellationToken ct = default)
    {
        var row = await RequireAsync(organizationId, exportId, ct);
        if (!string.Equals(row.Status, nameof(OnPageExportStatus.Failed), StringComparison.Ordinal))
        {
            throw new ConflictException("Only a failed export can be retried.");
        }

        var report = await _reports.GetAsync(organizationId, row.ReportId, ct) ?? throw new NotFoundException("OnPageReport", row.ReportId);
        OnPageReportRules.TryParseFormat(row.Format, out var format);
        OnPageExportRules.TryParseDataset(row.Dataset, out var dataset);
        return await QueueAsync(organizationId, userId, report, format, dataset, null, ct);
    }

    /// <summary>The dataset of the request: a PDF is always the executive summary; a CSV names one dataset built from a section the report selected.</summary>
    private static OnPageExportDataset ResolveDataset(OnPageReportRow report, OnPageReportFormat format, OnPageExportRequestInput input)
    {
        var config = ParseConfig(report);

        if (input.Sections is { Count: > 0 })
        {
            foreach (var section in input.Sections)
            {
                if (!OnPageReportRules.TryParseSection(section, out var parsed) || !config.Sections.Contains(OnPageReportRules.SectionKey(parsed), StringComparer.Ordinal))
                {
                    throw Invalid("sections", $"'{section}' is not a section of this report.");
                }
            }
        }

        var hasDataset = !string.IsNullOrWhiteSpace(input.Dataset);
        if (format == OnPageReportFormat.Pdf)
        {
            if (hasDataset && !(OnPageExportRules.TryParseDataset(input.Dataset, out var d) && d == OnPageExportDataset.ExecutiveSummary))
            {
                throw Invalid("dataset", "A PDF export is always the executive summary.");
            }
            return OnPageExportDataset.ExecutiveSummary;
        }

        OnPageExportDataset dataset;
        if (!hasDataset)
        {
            // The export dialog offers only "CSV (detailed issue and page data)": that is the default when no dataset is named.
            dataset = DefaultCsvDataset(config) ?? throw Invalid("dataset", "The report has no section that can be exported as CSV.");
        }
        else if (!OnPageExportRules.TryParseDataset(input.Dataset, out dataset) || dataset == OnPageExportDataset.ExecutiveSummary)
        {
            throw Invalid("dataset", "Choose a CSV dataset: issuesAndPages, technicalIssues, metadata, content, links, sitemap, performance or pageData.");
        }

        if (dataset == OnPageExportDataset.IssuesAndPages)
        {
            if (!config.Sections.Contains("technicalIssues", StringComparer.Ordinal) && !config.Sections.Contains("metadata", StringComparer.Ordinal)
                && !config.Sections.Contains("content", StringComparer.Ordinal))
            {
                throw Invalid("dataset", "Issues and page data needs the technical issues, metadata or content section in the report.");
            }
        }
        else if (dataset == OnPageExportDataset.PageData)
        {
            if (!config.Sections.Contains("metadata", StringComparer.Ordinal) && !config.Sections.Contains("content", StringComparer.Ordinal))
            {
                throw Invalid("dataset", "Page data needs the metadata or content section in the report.");
            }
        }
        else if (!config.Sections.Contains(OnPageReportRules.SectionKey(OnPageExportRules.SectionOf(dataset)!.Value), StringComparer.Ordinal))
        {
            throw Invalid("dataset", $"The report does not include the {OnPageExportRules.DatasetLabel(dataset)} section.");
        }
        return dataset;
    }

    /// <summary>The detailed CSV when the report has issues or page sections; otherwise the first remaining section's own dataset.</summary>
    private static OnPageExportDataset? DefaultCsvDataset(OnPageReportStoredConfig config)
    {
        if (config.Sections.Contains("technicalIssues", StringComparer.Ordinal) || config.Sections.Contains("metadata", StringComparer.Ordinal)
            || config.Sections.Contains("content", StringComparer.Ordinal))
        {
            return OnPageExportDataset.IssuesAndPages;
        }
        foreach (var candidate in new[] { OnPageExportDataset.Links, OnPageExportDataset.Sitemap, OnPageExportDataset.Performance })
        {
            if (config.Sections.Contains(OnPageReportRules.SectionKey(OnPageExportRules.SectionOf(candidate)!.Value), StringComparer.Ordinal)) return candidate;
        }
        return null;
    }

    private async Task<OnPageExportDto> QueueAsync(Guid organizationId, Guid userId, OnPageReportRow report, OnPageReportFormat format, OnPageExportDataset dataset,
        string? key, CancellationToken ct)
    {
        if (report.Status is nameof(OnPageReportStatus.Failed) or nameof(OnPageReportStatus.Cancelled))
        {
            throw new ConflictException("A failed or cancelled report cannot be exported.");
        }
        _ = await _websites.GetAsync(organizationId, report.WebsiteId, ct) ?? throw new NotFoundException("Website", report.WebsiteId);

        var active = await _exports.GetActiveAsync(organizationId, report.Id, format.ToString(), dataset.ToString(), ct);
        if (active is not null) return ToDto(active);

        await _entitlements.EnsureWithinLimitAsync(organizationId, FeatureCodes.OnPageReportExportsPerMonth, 1, ct);

        var config = ParseConfig(report);
        var filters = JsonSerializer.Serialize(new { config.Severity, config.Category, config.PageScope, config.DateFrom, config.DateTo }, Json);
        var name = Truncate($"{report.Name} - {OnPageExportRules.DatasetLabel(dataset)}", OnPageExportRules.MaxNameLength);
        var now = _clock.UtcNow;
        var id = Guid.NewGuid();

        var inserted = await _exports.TryInsertAsync(new NewOnPageExport(id, organizationId, report.WebsiteId, report.Id, name, format.ToString(), dataset.ToString(), filters, key,
            userId, now, OnPageReportHistory.Append(null, nameof(OnPageExportStatus.Queued), now, "Export requested")), ct);

        if (!inserted)
        {
            // Lost a race with the same idempotency key or an identical active export: return the winner, never meter twice.
            var winner = (key is null ? null : await _exports.GetByIdempotencyKeyAsync(organizationId, userId, key, ct))
                         ?? await _exports.GetActiveAsync(organizationId, report.Id, format.ToString(), dataset.ToString(), ct)
                         ?? throw new ConflictException("The export request could not be saved. Try again.");
            return ToDto(winner);
        }

        await _entitlements.RecordUsageAsync(organizationId, FeatureCodes.OnPageReportExportsPerMonth, 1, userId, "On-Page export requested", ct);
        _logger.LogInformation("On-Page export {ExportId} queued for report {ReportId} ({Format}, {Dataset})", id, report.Id, format, dataset);
        return ToDto(await RequireAsync(organizationId, id, ct));
    }

    // ---------------- cancel / archive ----------------

    public async Task<OnPageExportDto> CancelAsync(Guid organizationId, Guid exportId, CancellationToken ct = default)
    {
        var row = await RequireAsync(organizationId, exportId, ct);
        OnPageExportRules.TryParseStatus(row.Status, out var status);
        if (status == OnPageExportStatus.Cancelled) return ToDto(row);
        if (!OnPageExportRules.IsActive(status)) throw new ConflictException("Only a queued or running export can be cancelled.");

        var now = _clock.UtcNow;
        var cancelled = await _exports.TryCancelAsync(organizationId, exportId, OnPageReportHistory.Append(row.StatusHistoryJson, nameof(OnPageExportStatus.Cancelled), now, "Cancelled by user"), now, ct);
        var current = await RequireAsync(organizationId, exportId, ct);
        if (!cancelled)
        {
            // The worker finished or failed it in the meantime.
            if (current.Status == nameof(OnPageExportStatus.Cancelled)) return ToDto(current);
            throw new ConflictException("The export is no longer running and cannot be cancelled.");
        }

        await CompensateAsync(row, ct);
        return ToDto(current);
    }

    public async Task<OnPageExportDto> ArchiveAsync(Guid organizationId, Guid exportId, CancellationToken ct = default)
    {
        var row = await RequireAsync(organizationId, exportId, ct);
        OnPageExportRules.TryParseStatus(row.Status, out var status);
        if (status == OnPageExportStatus.Archived) return ToDto(row);
        if (OnPageExportRules.IsActive(status)) throw new ConflictException("Cancel the export before deleting it.");

        var now = _clock.UtcNow;
        if (!await _exports.ArchiveAsync(organizationId, exportId, OnPageReportHistory.Append(row.StatusHistoryJson, nameof(OnPageExportStatus.Archived), now, "Archived by user"), now, ct))
        {
            throw new ConflictException("The export could not be archived in its current state.");
        }
        _logger.LogInformation("On-Page export {ExportId} archived (file removed, record kept)", exportId);
        return ToDto(await RequireAsync(organizationId, exportId, ct));
    }

    // ---------------- reads ----------------

    public async Task<PagedResult<OnPageExportDto>> ListAsync(Guid organizationId, OnPageExportListFilter filter, CancellationToken ct = default)
    {
        var page = await _exports.ListAsync(organizationId, filter, ct);
        return new PagedResult<OnPageExportDto>(page.Items.Select(ToDto).ToList(), filter.Page, filter.PageSize, page.Total);
    }

    public async Task<OnPageExportDto> GetAsync(Guid organizationId, Guid exportId, CancellationToken ct = default)
    {
        var row = await RequireAsync(organizationId, exportId, ct);
        var dto = ToDto(row);
        return dto with { EstimatedSizeBytes = await EstimatedSizeAsync(row, ct), EstimatedSeconds = EstimatedSeconds(row) };
    }

    /// <summary>The expected size of a not-yet-completed export: the average of the organization's recent completed exports of the same format and dataset (null when there is none).</summary>
    private async Task<long?> EstimatedSizeAsync(OnPageExportRow row, CancellationToken ct) =>
        row.Status is nameof(OnPageExportStatus.Queued) or nameof(OnPageExportStatus.Processing) or nameof(OnPageExportStatus.Finalizing)
            ? await _exports.GetAverageSizeAsync(row.OrganizationId, row.Format, row.Dataset, ct)
            : null;

    private static int? EstimatedSeconds(OnPageExportRow row) =>
        row.Status is nameof(OnPageExportStatus.Queued) or nameof(OnPageExportStatus.Processing) or nameof(OnPageExportStatus.Finalizing)
        && OnPageExportRules.TryParseDataset(row.Dataset, out var dataset)
            ? OnPageReportEstimates.ExportSeconds(dataset, string.Equals(row.Format, nameof(OnPageReportFormat.Pdf), StringComparison.OrdinalIgnoreCase))
            : null;

    public async Task<OnPageExportStatusDto> GetStatusAsync(Guid organizationId, Guid exportId, CancellationToken ct = default)
    {
        var r = await RequireAsync(organizationId, exportId, ct);
        return new OnPageExportStatusDto(r.Id, r.Status, r.ProgressPercent, r.RequestedAt, r.StartedAt, r.CompletedAt, r.SizeBytes, r.Error, r.AttemptCount,
            OnPageReportHistory.Parse(r.StatusHistoryJson), await EstimatedSizeAsync(r, ct), EstimatedSeconds(r));
    }

    private async Task<OnPageExportRow> RequireAsync(Guid organizationId, Guid exportId, CancellationToken ct) =>
        await _exports.GetAsync(organizationId, exportId, ct) ?? throw new NotFoundException("OnPageExport", exportId);

    private OnPageExportDto ToDto(OnPageExportRow r)
    {
        var available = r.Status == nameof(OnPageExportStatus.Completed) && r.HasFile && r.FileDeletedAt is null && (r.ExpiresAt is null || r.ExpiresAt > _clock.UtcNow);
        return new OnPageExportDto(r.Id, r.ReportId, r.ReportName, r.ReportType, r.WebsiteId, r.AuditSnapshotId, r.Name, r.Format, r.Dataset, r.Status, r.ProgressPercent,
            r.RequestedAt, r.StartedAt, r.CompletedAt, r.RequestedBy, r.RequestedByName, r.SizeBytes, r.ExpiresAt, available, r.Error, r.AttemptCount);
    }

    private static OnPageReportStoredConfig ParseConfig(OnPageReportRow r) =>
        JsonSerializer.Deserialize<OnPageReportStoredConfig>(r.ConfigJson, Json)
        ?? throw new InvalidOperationException("The stored report configuration is invalid.");

    // ---------------- download ----------------

    public async Task<OnPageExportDownload> DownloadAsync(Guid organizationId, Guid exportId, CancellationToken ct = default)
    {
        var file = await _exports.GetFileAsync(organizationId, exportId, ct) ?? throw new NotFoundException("OnPageExport", exportId);
        var download = await AuthorizeAsync(organizationId, file, ct);
        await _exports.RecordDownloadAsync(organizationId, exportId, _clock.UtcNow, ct);
        _logger.LogInformation("On-Page export {ExportId} downloaded ({Size} bytes)", exportId, download.Bytes.Length);
        return download;
    }

    public async Task<OnPageExportDownload> DownloadReportFileAsync(Guid organizationId, Guid reportId, CancellationToken ct = default)
    {
        var file = await _exports.GetReportFileAsync(organizationId, reportId, ct) ?? throw new NotFoundException("OnPageReport", reportId);
        var download = await AuthorizeAsync(organizationId, file, ct);
        _logger.LogInformation("On-Page report file {ReportId} downloaded ({Size} bytes)", reportId, download.Bytes.Length);
        return download;
    }

    /// <summary>
    /// F2.7: the caller's organization (from the token, applied in every query) must own the website, the report and the export; the file reference must
    /// exist, the status must be Completed, the bytes must still be stored, retention must not have expired and the checksum must match.
    /// </summary>
    private async Task<OnPageExportDownload> AuthorizeAsync(Guid organizationId, OnPageStoredFileRow file, CancellationToken ct)
    {
        _ = await _websites.GetAsync(organizationId, file.WebsiteId, ct) ?? throw new NotFoundException("Website", file.WebsiteId);
        var report = await _reports.GetAsync(organizationId, file.ReportId, ct) ?? throw new NotFoundException("OnPageReport", file.ReportId);
        if (report.WebsiteId != file.WebsiteId) throw new NotFoundException("OnPageReport", file.ReportId);

        if (!string.Equals(file.Status, nameof(OnPageExportStatus.Completed), StringComparison.Ordinal))
        {
            throw new ConflictException($"The export is {file.Status} and cannot be downloaded.");
        }
        if (string.IsNullOrWhiteSpace(file.FileName) || string.IsNullOrWhiteSpace(file.Checksum))
        {
            throw new ConflictException("This export has no file.");
        }
        if (file.FileDeletedAt is not null || file.FileBytes is null || (file.ExpiresAt is { } expires && expires <= _clock.UtcNow))
        {
            throw new ConflictException(ExpiredMessage);
        }
        if (!string.Equals(Convert.ToHexString(SHA256.HashData(file.FileBytes)), file.Checksum, StringComparison.OrdinalIgnoreCase))
        {
            _logger.LogError("On-Page file {FileId} failed its integrity check", file.Id);
            throw new ConflictException("The stored file failed its integrity check.");
        }

        return new OnPageExportDownload(file.FileName, file.ContentType ?? "application/octet-stream", file.FileBytes);
    }

    // ---------------- generation (worker) ----------------

    public async Task<int> ProcessPendingAsync(TimeSpan lease, int batchSize, CancellationToken ct = default)
    {
        foreach (var stuck in await _exports.FailExhaustedAsync(_clock.UtcNow, _options.MaxAttempts, ct))
        {
            _logger.LogWarning("On-Page export {ExportId} failed after {Attempts} attempts (worker did not finish)", stuck.Id, stuck.AttemptCount);
            await CompensateAsync(stuck, ct);
        }

        var processed = 0;
        while (processed < Math.Max(1, batchSize) && !ct.IsCancellationRequested)
        {
            var claimed = await _exports.TryClaimNextAsync(_clock.UtcNow, lease, _options.MaxAttempts, ct);
            if (claimed is null) break;
            await GenerateAsync(claimed, ct);
            processed++;
        }
        return processed;
    }

    private async Task GenerateAsync(OnPageExportRow row, CancellationToken ct)
    {
        var current = OnPageExportStatus.Processing;
        var history = row.StatusHistoryJson;
        try
        {
            history = OnPageReportHistory.Append(history, nameof(OnPageExportStatus.Processing), _clock.UtcNow, $"Generation started (attempt {row.AttemptCount})");
            if (!await _exports.TransitionAsync(row.Id, nameof(OnPageExportStatus.Processing), nameof(OnPageExportStatus.Processing), 10, history, null, null, null, _clock.UtcNow, ct))
            {
                _logger.LogInformation("On-Page export {ExportId} left Processing before it started (cancelled); skipping", row.Id);
                return;
            }

            var report = await _reports.GetAsync(row.OrganizationId, row.ReportId, ct) ?? throw new NotFoundException("OnPageReport", row.ReportId);
            if (!OnPageExportRules.TryParseDataset(row.Dataset, out var dataset)) throw Invalid("dataset", "The export dataset is not supported.");
            var isPdf = string.Equals(row.Format, nameof(OnPageReportFormat.Pdf), StringComparison.OrdinalIgnoreCase);

            var data = await _data.BuildForExportAsync(report, ParseConfig(report), dataset, isPdf ? _options.ExecutiveSummaryRows : _options.MaxRows, ct);
            if (data.Sections.Count == 0 || data.Sections.All(s => s.Status == OnPageReportRules.Unavailable))
            {
                var reason = data.Sections.FirstOrDefault()?.Reason ?? "The source data is no longer available.";
                throw Invalid("report", $"The export has no data: {reason}");
            }

            Guard(current, OnPageExportStatus.Finalizing);
            history = OnPageReportHistory.Append(history, nameof(OnPageExportStatus.Finalizing), _clock.UtcNow, data.IsPartial ? "Some data is partial or unavailable" : null);
            if (!await _exports.TransitionAsync(row.Id, nameof(OnPageExportStatus.Processing), nameof(OnPageExportStatus.Finalizing), 80, history, null, null, null, _clock.UtcNow, ct))
            {
                _logger.LogInformation("On-Page export {ExportId} left Processing (cancelled or reclaimed); skipping", row.Id);
                return;
            }
            current = OnPageExportStatus.Finalizing;

            var bytes = isPdf
                ? await _pdf.RenderAsync(OnPageReportWriter.ToExecutiveSummaryHtml(data, _options.ExecutiveSummaryRows), ct)
                : Encoding.UTF8.GetBytes(OnPageReportWriter.ToDatasetCsv(data, OnPageExportRules.DatasetKey(dataset)));
            ValidateFile(bytes, isPdf);

            var now = _clock.UtcNow;
            Guard(current, OnPageExportStatus.Completed);
            history = OnPageReportHistory.Append(history, nameof(OnPageExportStatus.Completed), now, null);
            var file = new OnPageReportFile(FileName(report.Name, dataset, isPdf, now), isPdf ? "application/pdf" : "text/csv; charset=utf-8", bytes,
                Convert.ToHexString(SHA256.HashData(bytes)));
            if (await _exports.CompleteAsync(row.Id, history, file, await ExpiryAsync(row.OrganizationId, now, ct), now, ct))
            {
                _logger.LogInformation("On-Page export {ExportId} completed ({Size} bytes, partial: {Partial})", row.Id, bytes.Length, data.IsPartial);
                await NotifyAsync(row, succeeded: true);
            }
            else
            {
                _logger.LogInformation("On-Page export {ExportId} was cancelled while finalizing; file discarded", row.Id);
            }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw; // shutting down: the lease expires and the export is reclaimed
        }
        catch (Exception ex)
        {
            await FailAsync(row, current, history, ex);
        }
    }

    /// <summary>F2.10: transient failures go back to Queued (until the attempt limit) with a backoff; everything else fails at once and returns the usage.</summary>
    private async Task FailAsync(OnPageExportRow row, OnPageExportStatus current, string history, Exception ex)
    {
        var transient = ExportFailureClassifier.IsTransient(ex);
        var message = Truncate(ex is DomainException ? ex.Message : "Export generation failed. Try again or contact support.", 1000);
        var now = _clock.UtcNow;

        if (transient && row.AttemptCount < _options.MaxAttempts && OnPageExportStateMachine.CanTransition(current, OnPageExportStatus.Queued))
        {
            _logger.LogWarning(ex, "On-Page export {ExportId} hit a transient failure (attempt {Attempt} of {Max}); re-queued", row.Id, row.AttemptCount, _options.MaxAttempts);
            var queued = OnPageReportHistory.Append(history, nameof(OnPageExportStatus.Queued), now, $"Retry after a transient failure (attempt {row.AttemptCount} of {_options.MaxAttempts})");
            await _exports.TransitionAsync(row.Id, current.ToString(), nameof(OnPageExportStatus.Queued), 0, queued, message, "Transient",
                now.AddSeconds(Math.Max(0, _options.RetryBackoffSeconds) * row.AttemptCount), now, CancellationToken.None);
            return;
        }

        _logger.LogError(ex, "On-Page export {ExportId} failed ({Kind})", row.Id, transient ? "transient, attempts exhausted" : "permanent");
        var failed = OnPageReportHistory.Append(history, nameof(OnPageExportStatus.Failed), now, message);
        if (await _exports.TransitionAsync(row.Id, current.ToString(), nameof(OnPageExportStatus.Failed), 100, failed, message, transient ? "Transient" : "Permanent", null, now, CancellationToken.None))
        {
            await CompensateAsync(row, CancellationToken.None);
            await NotifyAsync(row, succeeded: false);
        }
    }

    /// <summary>"Notify me when ready": best effort, never throws into generation.</summary>
    private async Task NotifyAsync(OnPageExportRow row, bool succeeded)
    {
        if (_notifier is null) return;
        try
        {
            await _notifier.NotifyExportFinishedAsync(row.OrganizationId, row.WebsiteId, row.Id, row.Name, row.RequestedBy, succeeded, CancellationToken.None);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Notification for On-Page export {ExportId} failed", row.Id);
        }
    }

    private static void Guard(OnPageExportStatus from, OnPageExportStatus to)
    {
        if (!OnPageExportStateMachine.CanTransition(from, to)) throw new ConflictException($"An export cannot move from {from} to {to}.");
    }

    /// <summary>F2.6: the output must be a non-empty file within the size cap, a real PDF or valid UTF-8 text.</summary>
    private void ValidateFile(byte[] bytes, bool isPdf)
    {
        if (bytes.Length == 0) throw Invalid("report", "The generated file is empty.");
        if (bytes.Length > _options.MaxFileBytes) throw Invalid("report", "The generated export is larger than the allowed file size. Choose a smaller dataset.");
        if (isPdf)
        {
            if (bytes.Length < 5 || bytes[0] != '%' || bytes[1] != 'P' || bytes[2] != 'D' || bytes[3] != 'F') throw Invalid("report", "The generated file is not a valid PDF.");
            return;
        }
        try
        {
            _ = new UTF8Encoding(false, true).GetString(bytes);
        }
        catch (DecoderFallbackException)
        {
            throw Invalid("report", "The generated CSV is not valid UTF-8.");
        }
    }

    /// <summary>The export lives for the configured days, shortened by the organization's audit_retention_days plan limit when it has one.</summary>
    private async Task<DateTimeOffset> ExpiryAsync(Guid organizationId, DateTimeOffset now, CancellationToken ct)
    {
        var days = Math.Max(1, _options.RetentionDays);
        try
        {
            var snapshot = await _entitlements.GetSnapshotAsync(organizationId, ct);
            var item = snapshot.Items.FirstOrDefault(i => string.Equals(i.FeatureCode, FeatureCodes.AuditRetentionDays, StringComparison.OrdinalIgnoreCase));
            if (item?.Limit is { } limit && limit > 0) days = (int)Math.Min(days, limit);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogWarning(ex, "Plan retention could not be read for organization {OrganizationId}; using {Days} days", organizationId, days);
        }
        return now.AddDays(days);
    }

    /// <summary>A failed or cancelled export does not consume the plan allowance: the usage recorded at request time is reversed.</summary>
    private async Task CompensateAsync(OnPageExportRow row, CancellationToken ct)
    {
        try
        {
            await _entitlements.RecordUsageAsync(row.OrganizationId, FeatureCodes.OnPageReportExportsPerMonth, -1, row.RequestedBy, "On-Page export not delivered (compensation)", ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogWarning(ex, "Usage compensation failed for On-Page export {ExportId}", row.Id);
        }
    }

    // ---------------- retention ----------------

    public async Task<int> RunCleanupAsync(CancellationToken ct = default)
    {
        var now = _clock.UtcNow;
        var runs = 0;
        foreach (var organizationId in await _exports.ListOrganizationsWithExpiredFilesAsync(now, 200, ct))
        {
            var key = $"export-cleanup:{organizationId:N}:{now.UtcDateTime:yyyyMMdd}";
            var runId = await _exports.TryBeginCleanupAsync(organizationId, key, now, now.AddHours(-1), OnPageExportRules.MaxCleanupRunAttempts, ct);
            if (runId is not { } id) continue; // already done today, or running elsewhere

            try
            {
                var files = 0;
                long bytes = 0;
                for (var batch = 0; batch < OnPageExportRules.MaxCleanupBatches; batch++)
                {
                    var result = await _exports.DeleteExpiredFilesAsync(organizationId, _clock.UtcNow, _options.CleanupBatchSize, ct);
                    files += result.FilesRemoved;
                    bytes += result.BytesFreed;
                    if (result.FilesRemoved < _options.CleanupBatchSize) break;
                }
                await _exports.CompleteCleanupAsync(id, files, bytes, _clock.UtcNow, ct);
                runs++;
                _logger.LogInformation("On-Page export cleanup for organization {OrganizationId} removed {Files} file(s), {Bytes} bytes", organizationId, files, bytes);
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                // A storage failure marks only this organization's run Failed; it is retried on the next tick (up to the attempt limit).
                _logger.LogError(ex, "On-Page export cleanup failed for organization {OrganizationId}", organizationId);
                await _exports.FailCleanupAsync(id, Truncate(ex.Message, 500), _clock.UtcNow, CancellationToken.None);
            }
        }
        return runs;
    }

    // ---------------- helpers ----------------

    private static string Truncate(string value, int max) => value.Length <= max ? value : value[..max];

    private static string FileName(string reportName, OnPageExportDataset dataset, bool pdf, DateTimeOffset now)
    {
        var slug = new string(reportName.ToLowerInvariant().Select(c => char.IsAsciiLetterOrDigit(c) ? c : '-').ToArray()).Trim('-');
        if (slug.Length > 40) slug = slug[..40].Trim('-');
        if (slug.Length == 0) slug = "report";
        var kind = new string(OnPageExportRules.DatasetKey(dataset).SelectMany(c => char.IsUpper(c) ? new[] { '-', char.ToLowerInvariant(c) } : new[] { c }).ToArray());
        return $"onpage-{slug}-{kind}-{now:yyyyMMdd}.{(pdf ? "pdf" : "csv")}";
    }
}

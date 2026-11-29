using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.OnPageReports;

namespace SpocOrbit.Platform.Application.Ports.In;

/// <summary>DG-ON-014 Flow 2: export requests, queue/progress/history, authorized download, retry/cancel/archive, background generation and file retention. Tenant scoped.</summary>
public interface IOnPageReportExportService
{
    /// <summary>Validates and queues a PDF/CSV export of a report. An active export of the same report, format and dataset (or a repeated idempotency key) is returned instead of a new one.</summary>
    Task<OnPageExportDto> RequestAsync(Guid organizationId, Guid userId, OnPageExportRequestInput input, string? idempotencyKey, CancellationToken ct = default);

    /// <summary>Queues a new export from a Failed one (same report, format and dataset).</summary>
    Task<OnPageExportDto> RetryAsync(Guid organizationId, Guid userId, Guid exportId, CancellationToken ct = default);

    Task<OnPageExportDto> CancelAsync(Guid organizationId, Guid exportId, CancellationToken ct = default);

    /// <summary>Removes the file and marks the export Archived; the record is kept. Idempotent.</summary>
    Task<OnPageExportDto> ArchiveAsync(Guid organizationId, Guid exportId, CancellationToken ct = default);

    Task<PagedResult<OnPageExportDto>> ListAsync(Guid organizationId, OnPageExportListFilter filter, CancellationToken ct = default);
    Task<OnPageExportDto> GetAsync(Guid organizationId, Guid exportId, CancellationToken ct = default);
    Task<OnPageExportStatusDto> GetStatusAsync(Guid organizationId, Guid exportId, CancellationToken ct = default);

    /// <summary>Runs every download check (ownership, completion, file, expiry, integrity) and returns the file. Throws NotFound / Conflict.</summary>
    Task<OnPageExportDownload> DownloadAsync(Guid organizationId, Guid exportId, CancellationToken ct = default);

    /// <summary>The same authorization for the file generated with a Flow 1 report.</summary>
    Task<OnPageExportDownload> DownloadReportFileAsync(Guid organizationId, Guid reportId, CancellationToken ct = default);

    /// <summary>Worker entry point: fails exhausted exports and generates due ones. Returns the number processed.</summary>
    Task<int> ProcessPendingAsync(TimeSpan lease, int batchSize, CancellationToken ct = default);

    /// <summary>Worker entry point: removes expired export files (bytes only) per organization and day. Returns the number of cleanup runs executed.</summary>
    Task<int> RunCleanupAsync(CancellationToken ct = default);
}

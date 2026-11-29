using SpocOrbit.Platform.Application.Models.OnPageReports;

namespace SpocOrbit.Platform.Application.Ports.Out;

/// <summary>
/// DG-ON-014 Flow 2: persistence of export jobs and their stored files. Every tenant statement filters organization_id; the claim, fail-exhausted and
/// cleanup operations are worker-only. List and detail rows never carry the file bytes: only <see cref="GetFileAsync"/> and <see cref="GetReportFileAsync"/> load them.
/// </summary>
public interface IOnPageReportExportRepository
{
    /// <summary>Inserts a Queued export. Returns false when the idempotency key or the active-export unique index already holds a row.</summary>
    Task<bool> TryInsertAsync(NewOnPageExport export, CancellationToken ct = default);

    Task<OnPageExportRow?> GetAsync(Guid organizationId, Guid exportId, CancellationToken ct = default);
    Task<OnPageExportRow?> GetByIdempotencyKeyAsync(Guid organizationId, Guid requestedBy, string idempotencyKey, CancellationToken ct = default);

    /// <summary>The Queued/Processing/Finalizing export of the same report, format and dataset, if any.</summary>
    Task<OnPageExportRow?> GetActiveAsync(Guid organizationId, Guid reportId, string format, string dataset, CancellationToken ct = default);

    Task<RowPage<OnPageExportRow>> ListAsync(Guid organizationId, OnPageExportListFilter filter, CancellationToken ct = default);

    /// <summary>The stored file of an export with the ownership facts needed to authorize a download.</summary>
    Task<OnPageStoredFileRow?> GetFileAsync(Guid organizationId, Guid exportId, CancellationToken ct = default);

    /// <summary>The stored file of a Flow 1 report (onpage_reports) in the same shape.</summary>
    Task<OnPageStoredFileRow?> GetReportFileAsync(Guid organizationId, Guid reportId, CancellationToken ct = default);

    /// <summary>Average size of the organization's most recent completed exports of the format and dataset (the estimate for a pending one); null when there is none.</summary>
    Task<long?> GetAverageSizeAsync(Guid organizationId, string format, string dataset, CancellationToken ct = default);

    Task RecordDownloadAsync(Guid organizationId, Guid exportId, DateTimeOffset now, CancellationToken ct = default);

    /// <summary>Atomically claims the next due export (Queued and past not_before, or in flight with an expired lease) and marks it Processing (UPDLOCK, READPAST).</summary>
    Task<OnPageExportRow?> TryClaimNextAsync(DateTimeOffset now, TimeSpan lease, int maxAttempts, CancellationToken ct = default);

    /// <summary>Compare-and-set status change; false when the row is no longer in <paramref name="fromStatus"/>. <paramref name="notBefore"/> delays a re-queued export.</summary>
    Task<bool> TransitionAsync(Guid exportId, string fromStatus, string toStatus, int progressPercent, string historyJson, string? error, string? errorKind,
        DateTimeOffset? notBefore, DateTimeOffset now, CancellationToken ct = default);

    /// <summary>Finalizing -> Completed together with the generated file and its expiry.</summary>
    Task<bool> CompleteAsync(Guid exportId, string historyJson, OnPageReportFile file, DateTimeOffset expiresAt, DateTimeOffset now, CancellationToken ct = default);

    /// <summary>Fails in-flight exports whose lease expired after the last allowed attempt and returns them (so usage can be compensated).</summary>
    Task<IReadOnlyList<OnPageExportRow>> FailExhaustedAsync(DateTimeOffset now, int maxAttempts, CancellationToken ct = default);

    /// <summary>User cancel: Queued/Processing/Finalizing -> Cancelled for the organization's export. False when it is not (or no longer) active.</summary>
    Task<bool> TryCancelAsync(Guid organizationId, Guid exportId, string historyJson, DateTimeOffset now, CancellationToken ct = default);

    /// <summary>Completed/Failed/Cancelled -> Archived: drops the file bytes, keeps the record. False when the export is not in one of those states.</summary>
    Task<bool> ArchiveAsync(Guid organizationId, Guid exportId, string historyJson, DateTimeOffset now, CancellationToken ct = default);

    // ---- retention cleanup (file bytes only) ----

    /// <summary>Organizations that still hold expired export files.</summary>
    Task<IReadOnlyList<Guid>> ListOrganizationsWithExpiredFilesAsync(DateTimeOffset now, int limit, CancellationToken ct = default);

    /// <summary>Claims the cleanup run of <paramref name="idempotencyKey"/> (one per organization and day, retried up to <paramref name="maxAttempts"/> times); null when it already completed or is running.</summary>
    Task<Guid?> TryBeginCleanupAsync(Guid organizationId, string idempotencyKey, DateTimeOffset now, DateTimeOffset staleBefore, int maxAttempts, CancellationToken ct = default);

    /// <summary>NULLs the bytes of up to <paramref name="batchSize"/> expired files of the organization. Rows are never deleted.</summary>
    Task<OnPageExportCleanupBatch> DeleteExpiredFilesAsync(Guid organizationId, DateTimeOffset now, int batchSize, CancellationToken ct = default);

    Task CompleteCleanupAsync(Guid runId, int filesRemoved, long bytesFreed, DateTimeOffset now, CancellationToken ct = default);
    Task FailCleanupAsync(Guid runId, string error, DateTimeOffset now, CancellationToken ct = default);
}

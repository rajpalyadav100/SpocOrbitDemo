using SpocOrbit.Platform.Application.Models.OnPageReports;

namespace SpocOrbit.Platform.Application.Ports.Out;

/// <summary>DG-ON-014: persistence of On-Page SEO report requests and their generated files. Every tenant statement filters organization_id; the claim operations are worker-only.</summary>
public interface IOnPageReportRepository
{
    /// <summary>Inserts a Queued report. Returns false when the (organization, requester, idempotency key) pair already exists.</summary>
    Task<bool> TryInsertAsync(NewOnPageReport report, CancellationToken ct = default);

    Task<OnPageReportRow?> GetAsync(Guid organizationId, Guid reportId, CancellationToken ct = default);
    Task<OnPageReportRow?> GetByIdempotencyKeyAsync(Guid organizationId, Guid requestedBy, string idempotencyKey, CancellationToken ct = default);

    /// <summary>Paged, filtered, sorted history. Sort and filter values are allow-listed by the validator and again here.</summary>
    Task<RowPage<OnPageReportRow>> ListAsync(Guid organizationId, OnPageReportListFilter filter, CancellationToken ct = default);

    /// <summary>Counts of the organization's reports by state, plus the export downloads, for the optional website and requested-at period.</summary>
    Task<OnPageReportOverviewRow> GetOverviewAsync(Guid organizationId, Guid? websiteId, DateTimeOffset? from, DateTimeOffset? to, CancellationToken ct = default);

    /// <summary>Atomically claims the next Queued report (or one whose lease expired) and marks it Processing (UPDLOCK, READPAST). Null when nothing is due.</summary>
    Task<OnPageReportRow?> TryClaimNextAsync(DateTimeOffset now, TimeSpan lease, int maxAttempts, CancellationToken ct = default);

    /// <summary>Compare-and-set status change; false when the row is no longer in <paramref name="from"/>.</summary>
    Task<bool> TransitionAsync(Guid reportId, string from, string to, int progressPercent, string historyJson, string? error, DateTimeOffset now, CancellationToken ct = default);

    /// <summary>Finalizing -> Completed together with the generated file and its retention expiry.</summary>
    Task<bool> CompleteAsync(Guid reportId, string historyJson, OnPageReportFile file, DateTimeOffset expiresAt, DateTimeOffset now, CancellationToken ct = default);

    /// <summary>Fails in-flight reports whose lease expired after the last allowed attempt and returns them (so usage can be compensated).</summary>
    Task<IReadOnlyList<OnPageReportRow>> FailExhaustedAsync(DateTimeOffset now, int maxAttempts, CancellationToken ct = default);

    /// <summary>Retention: drops the stored file bytes of reports past their expiry. Returns the number of files removed.</summary>
    Task<int> DeleteExpiredFilesAsync(DateTimeOffset now, CancellationToken ct = default);
}

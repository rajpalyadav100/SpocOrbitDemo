using SpocOrbit.Platform.Application.Models.AuditHistory;

namespace SpocOrbit.Platform.Application.Ports.Out;

/// <summary>GAP-18: storage of the unified issue status. Every statement filters organization and website.</summary>
public interface IIssueStatusRepository
{
    /// <summary>Counts the target's findings by persisted status and its lifecycle issues.</summary>
    Task<IssueStatusTargetCountsRow> GetTargetCountsAsync(Guid organizationId, Guid websiteId, IssueStatusTarget target, CancellationToken ct = default);

    /// <summary>
    /// In one transaction: sets <paramref name="status"/> on the target's lifecycle states that differ, appends an event per changed state
    /// (classification unchanged, <paramref name="userId"/> as actor), and sets <paramref name="findingStatus"/> on the target's open or ignored findings.
    /// </summary>
    Task<IssueStatusApplyRow> ApplyAsync(Guid organizationId, Guid websiteId, IssueStatusTarget target, string status, int findingStatus, Guid userId,
        DateTimeOffset now, CancellationToken ct = default);
}

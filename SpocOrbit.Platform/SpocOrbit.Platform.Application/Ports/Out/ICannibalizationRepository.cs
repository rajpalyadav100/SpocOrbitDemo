using SpocOrbit.Platform.Application.Models.Keywords;

namespace SpocOrbit.Platform.Application.Ports.Out;

/// <summary>
/// BE-ON-010: persistence for cannibalization candidates, their review history and the analysis run queue. Candidates are unique per
/// (website, fingerprint); every query filters <c>organization_id</c> and <c>website_id</c>.
/// </summary>
public interface ICannibalizationRepository
{
    /// <summary>Queues a run unless one is already Pending/Running for the audit; returns that run's id and whether this call created it.</summary>
    Task<(Guid Id, bool Created)> TryEnqueueAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, Guid? requestedBy, DateTimeOffset now,
        CancellationToken ct = default);

    /// <summary>Atomically claims one Pending run (or a Running one whose lease expired) and counts the attempt. Null when there is nothing to do.</summary>
    Task<CannibalizationWorkItem?> ClaimNextAsync(DateTimeOffset now, DateTimeOffset leaseCutoff, CancellationToken ct = default);

    Task CompleteAsync(Guid runId, int candidatesFound, DateTimeOffset now, CancellationToken ct = default);

    /// <summary>Puts a Running run back to Pending after a transient failure (it will be claimed again).</summary>
    Task RequeueAsync(Guid runId, string errorCode, CancellationToken ct = default);

    Task FailAsync(Guid runId, string errorCode, DateTimeOffset now, CancellationToken ct = default);

    Task<CannibalizationRunRow?> GetActiveRunAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, CancellationToken ct = default);

    /// <summary>Inserts new candidates or updates recurring ones (status is kept; a Resolved candidate that is detected again is reopened).
    /// A "Detected" history row is written for new and reopened candidates.</summary>
    Task UpsertCandidatesAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, IReadOnlyList<CandidateUpsert> candidates, DateTimeOffset now,
        CancellationToken ct = default);

    /// <summary>Marks Open/InReview candidates that were not detected by the latest successful run as Resolved. Returns the number changed.</summary>
    Task<int> ResolveMissingAsync(Guid organizationId, Guid websiteId, IReadOnlyList<string> detectedFingerprints, DateTimeOffset now,
        CancellationToken ct = default);

    Task<(IReadOnlyList<CannibalizationRow> Items, long Total)> ListAsync(Guid organizationId, Guid websiteId, CannibalizationFilter filter, int offset,
        int take, CancellationToken ct = default);

    Task<CannibalizationRow?> GetAsync(Guid organizationId, Guid websiteId, Guid candidateId, CancellationToken ct = default);

    Task<IReadOnlyList<CannibalizationHistoryRow>> ListHistoryAsync(Guid organizationId, Guid websiteId, Guid candidateId, CancellationToken ct = default);

    /// <summary>Candidates that count as "detected" (not Resolved), grouped by search intent. Same population as the default candidate list.</summary>
    Task<IReadOnlyList<CannibalizationCountRow>> CountByIntentAsync(Guid organizationId, Guid websiteId, CancellationToken ct = default);

    /// <summary>Sets status and/or notes and writes the review-history row atomically.</summary>
    Task UpdateReviewAsync(Guid organizationId, Guid websiteId, Guid candidateId, string status, string? notes, string action, string previousStatus,
        Guid? userId, DateTimeOffset now, CancellationToken ct = default);

    /// <summary>Upserts the shared <c>seo_findings</c> row for the candidate (Create Fix Task) and returns its id.</summary>
    Task<Guid> UpsertFindingAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, string ruleCode, string ruleVersion, int category, int severity,
        string url, string? evidence, string description, string fingerprint, CancellationToken ct = default);

    /// <summary>Links the candidate to its finding and writes a "FixTaskCreated" history row atomically.</summary>
    Task SetFindingAsync(Guid organizationId, Guid websiteId, Guid candidateId, Guid findingId, Guid? userId, DateTimeOffset now,
        CancellationToken ct = default);
}

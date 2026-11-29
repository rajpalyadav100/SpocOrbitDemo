using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.Keywords;

namespace SpocOrbit.Platform.Application.Ports.In;

/// <summary>BE-ON-010.3-.6: cannibalization candidate analysis and review lifecycle. Results are potential candidates, never a diagnosis.</summary>
public interface ICannibalizationService
{
    /// <summary>Queues the analysis for a completed audit; an analysis already queued/running for it is returned unchanged.</summary>
    Task<CannibalizationRunResultDto> RunAsync(Guid organizationId, Guid userId, Guid websiteId, Guid auditId, CancellationToken ct = default);

    /// <summary>Worker entry point: claims and processes one queued run. Returns 1 when a run was handled, otherwise 0.</summary>
    Task<int> ProcessPendingAsync(TimeSpan lease, CancellationToken ct = default);

    Task<PagedResult<CannibalizationCandidateDto>> ListAsync(Guid organizationId, Guid websiteId, CannibalizationFilter filter, int page, int pageSize,
        CancellationToken ct = default);

    Task<CannibalizationDetailDto> GetAsync(Guid organizationId, Guid websiteId, Guid candidateId, CancellationToken ct = default);

    Task<CannibalizationEvidenceDto> GetEvidenceAsync(Guid organizationId, Guid websiteId, Guid candidateId, CancellationToken ct = default);

    /// <summary>Applies a review status transition and/or notes. Either <paramref name="status"/> or <paramref name="notes"/> must be given.</summary>
    Task<CannibalizationStatusUpdateDto> UpdateStatusAsync(Guid organizationId, Guid userId, Guid websiteId, Guid candidateId, string? status,
        string? notes, CancellationToken ct = default);

    /// <summary>Creates (idempotently) the Fix Center review item for the candidate. Advisory only; nothing on the website is changed.</summary>
    Task<CannibalizationFixTaskDto> CreateFixTaskAsync(Guid organizationId, Guid userId, Guid websiteId, Guid candidateId, string? note,
        Guid? assigneeUserId, CancellationToken ct = default);
}

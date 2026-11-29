using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.Fixes;
using SpocOrbit.Platform.Domain.Enum;

namespace SpocOrbit.Platform.Application.Ports.In;

/// <summary>BE-FIX-001 Fix Center: grouped overview of fixable problems, per-problem review marks, copy events and
/// activity. Read/organize only — nothing here changes a customer's website.</summary>
public interface IFixCenterService
{
    Task<FixCenterSummaryDto> GetSummaryAsync(Guid organizationId, Guid userId, Guid? websiteId, CancellationToken ct = default);

    Task<PagedResult<FixGroupListItemDto>> ListGroupsAsync(Guid organizationId, FixGroupFilter filter, int page, int pageSize,
        CancellationToken ct = default);

    Task<FixGroupDetailDto> GetGroupAsync(Guid organizationId, string ruleCode, Guid? websiteId, int page, int pageSize,
        CancellationToken ct = default);

    /// <summary>Records that a user copied a code example (client-reported; de-duplicated per user, example and minute).</summary>
    Task RecordCopyAsync(Guid organizationId, Guid userId, ProblemSource source, Guid findingId, Guid recommendationId,
        string codeExampleId, CancellationToken ct = default);

    /// <summary>Creates the active review mark, or updates it when <paramref name="ifMatch"/> carries the current version.</summary>
    Task<ReviewMarkResult> UpsertReviewMarkAsync(Guid organizationId, Guid userId, ProblemSource source, Guid findingId,
        string? note, Guid? assigneeUserId, string? ifMatch, CancellationToken ct = default);

    Task ClearReviewMarkAsync(Guid organizationId, Guid userId, ProblemSource source, Guid findingId, string? ifMatch,
        CancellationToken ct = default);

    Task<PagedResult<ReviewMarkListItemDto>> ListReviewMarksAsync(Guid organizationId, Guid userId, Guid? websiteId, string? assignee,
        string? state, int page, int pageSize, CancellationToken ct = default);

    Task<PagedResult<FixActivityDto>> GetActivityAsync(Guid organizationId, ProblemSource source, Guid findingId, int page, int pageSize,
        CancellationToken ct = default);
}

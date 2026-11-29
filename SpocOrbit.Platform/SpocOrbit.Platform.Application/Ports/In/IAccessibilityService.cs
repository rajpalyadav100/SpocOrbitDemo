using SpocOrbit.Platform.Application.Models.Accessibility;
using SpocOrbit.Platform.Domain.Enum;

namespace SpocOrbit.Platform.Application.Ports.In;

public interface IAccessibilityService
{
    /// <summary>Paged, filtered findings. Defaults to the latest completed crawl job when none is given.</summary>
    Task<A11yFindingsResponse> ListFindingsAsync(Guid organizationId, Guid websiteId, A11yFindingFilter filter,
        int page, int pageSize, CancellationToken ct = default);

    Task<AccessibilitySummaryDto> GetSummaryAsync(Guid organizationId, Guid websiteId, Guid? crawlJobId, CancellationToken ct = default);

    Task<A11yFindingDetailDto> GetFindingAsync(Guid organizationId, Guid websiteId, Guid findingId, CancellationToken ct = default);

    /// <summary>Global rule catalogue (not tenant data); any authenticated caller may read it.</summary>
    Task<IReadOnlyList<AccessibilityRuleDto>> ListRulesAsync(bool includeDisabled, CancellationToken ct = default);

    Task<A11yScannedPagesResponse> ListScannedPagesAsync(Guid organizationId, Guid websiteId, Guid? crawlJobId, string? status,
        int page, int pageSize, CancellationToken ct = default);

    /// <summary>Marks a finding Resolved (user applied the fix) or Ignored (won't-fix / false positive).
    /// If the same issue is detected again on a later crawl, it automatically re-opens.</summary>
    Task<A11yFindingDto> UpdateFindingStatusAsync(Guid organizationId, Guid websiteId, Guid findingId,
        FindingStatus status, CancellationToken ct = default);
}

using SpocOrbit.Platform.Application.Models.Performance;

namespace SpocOrbit.Platform.Application.Ports.In;

/// <summary>
/// DG-ON-012 Flow 2: page re-audit, before/after comparison and the page improvement timeline. The re-audit reuses the Flow 1 performance audit (same page, device and provider as the
/// baseline; plan limits apply) and never touches the baseline results. A comparison only pairs measurements of the same device, Lab/Field type and provider; everything else is reported
/// as unavailable with a reason. Comparisons are stored once per audit pair and kept as history.
/// </summary>
public interface IPerformanceComparisonService
{
    /// <summary>Queues a new performance audit of the same page on the baseline's devices. 409 when the page has no baseline, the baseline's provider is not the configured one, or another audit of the website is running.</summary>
    Task<PerformanceAuditDto> RequestReauditAsync(Guid organizationId, Guid userId, Guid websiteId, Guid pageId, PerformanceReauditInput input, CancellationToken ct = default);

    /// <summary>Compares a finished re-audit with the baseline audit for the page and stores the result (repeating the request returns the stored comparison).</summary>
    Task<PerformanceComparisonDto> CreateComparisonAsync(Guid organizationId, Guid userId, Guid websiteId, Guid pageId, PerformanceComparisonInput input, CancellationToken ct = default);

    /// <summary>The page's stored comparisons, newest first.</summary>
    Task<IReadOnlyList<PerformanceComparisonDto>> ListComparisonsAsync(Guid organizationId, Guid websiteId, Guid pageId, CancellationToken ct = default);

    /// <summary>The page's improvement timeline (audits, issues, recommendations, plans, checklist changes, re-audits and comparisons) oldest first.</summary>
    Task<IReadOnlyList<PerformanceTimelineEventDto>> GetImprovementHistoryAsync(Guid organizationId, Guid websiteId, Guid pageId, CancellationToken ct = default);
}

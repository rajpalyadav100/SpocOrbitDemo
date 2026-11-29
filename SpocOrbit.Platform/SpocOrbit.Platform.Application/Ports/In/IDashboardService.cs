using SpocOrbit.Platform.Application.Models.Dashboard;

namespace SpocOrbit.Platform.Application.Ports.In;

/// <summary>BE-DASH-001: filters shared by every dashboard section. The organization is never part of it (it comes from the token).
/// <c>TimeZone</c> is an IANA/Windows id (UTC when empty); <c>From</c>/<c>To</c> are inclusive local dates.</summary>
public sealed record DashboardQuery(Guid? WebsiteId, DateOnly? From, DateOnly? To, string? TimeZone);

/// <summary>BE-DASH-001: main dashboard aggregation. Composes the existing website, problem, plan, entitlement, ROI and audit data;
/// owns no tables. A website outside the organization is a 404. Optional sections degrade to "unavailable" with a reason instead of failing.</summary>
public interface IDashboardService
{
    Task<DashboardSummaryDto> GetSummaryAsync(Guid organizationId, DashboardQuery query, CancellationToken ct = default);
    Task<SeoHealthDto> GetSeoHealthAsync(Guid organizationId, DashboardQuery query, CancellationToken ct = default);
    Task<IssuesTrendDto> GetIssuesTrendAsync(Guid organizationId, DashboardQuery query, CancellationToken ct = default);
    Task<DashboardWebsitesDto> GetWebsitesAsync(Guid organizationId, DashboardQuery query, int page, int pageSize, CancellationToken ct = default);
    Task<RecentActivityDto> GetRecentActivityAsync(Guid organizationId, DashboardQuery query, int limit, CancellationToken ct = default);

    /// <summary>Availability of the quick actions for a caller with <paramref name="roles"/>. Informational only: every action is re-checked by its own endpoint.</summary>
    Task<DashboardCapabilitiesDto> GetCapabilitiesAsync(Guid organizationId, IReadOnlyCollection<string> roles, DashboardQuery query, CancellationToken ct = default);
}

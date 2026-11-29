using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.Problems;
using SpocOrbit.Platform.Domain.Enum;

namespace SpocOrbit.Platform.Application.Ports.In;

public interface IProblemService
{
    /// <summary>Summary counts + one page of filtered/sorted problems, org-wide across every
    /// website the caller's organization owns (or scoped to the websites named in the filters).</summary>
    Task<ProblemDashboardResponse> GetDashboardAsync(Guid organizationId, ProblemFilters filters,
        PageRequest page, CancellationToken ct = default);

    /// <summary>Organization-wide counts for the same filters (cached briefly per organization + filter set).</summary>
    Task<ProblemOverviewDto> GetOverviewAsync(Guid organizationId, ProblemFilters filters, CancellationToken ct = default);

    /// <summary>Websites, categories, severities, change/workflow statuses and rules for the filter controls.</summary>
    Task<ProblemFilterOptionsDto> GetFilterOptionsAsync(Guid organizationId, CancellationToken ct = default);

    /// <summary>Full detail for a single problem. Verifies the underlying website belongs to the
    /// caller's organization before returning anything (tenant isolation).</summary>
    Task<ProblemDetailDto> GetDetailAsync(Guid organizationId, ProblemSource source, Guid findingId,
        CancellationToken ct = default);
}

using MediatR;
using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.AuditHistory;
using SpocOrbit.Platform.Application.Models.BaseResponse;

namespace SpocOrbit.Platform.Application.Queries.ListAuditComparisons;

/// <summary>DG-ON-013 F1.4: stored snapshot comparisons of a website, most recent first (paged).</summary>
public class ListAuditComparisonsRequest : IRequest<ApiResponse<PagedResult<AuditComparisonListItemDto>>>
{
    public Guid WebsiteId { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 10;
}

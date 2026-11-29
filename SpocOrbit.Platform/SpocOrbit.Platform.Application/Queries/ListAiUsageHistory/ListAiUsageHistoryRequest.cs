using MediatR;
using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Recommendations;

namespace SpocOrbit.Platform.Application.Queries.ListAiUsageHistory;

/// <summary>BE-ON-011.9: paged AI usage history (timestamp, feature, credits, page) for the caller's organization.</summary>
public class ListAiUsageHistoryRequest : IRequest<ApiResponse<PagedResult<AiUsageHistoryItemDto>>>
{
    public Guid WebsiteId { get; set; }
    public DateTimeOffset? DateFrom { get; set; }
    public DateTimeOffset? DateTo { get; set; }
    public int PageNumber { get; set; } = 1;
    public int PageSize { get; set; } = 10;
}

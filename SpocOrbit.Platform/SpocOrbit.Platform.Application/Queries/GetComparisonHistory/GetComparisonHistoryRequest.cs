using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Monitoring;
using MediatR;

namespace SpocOrbit.Platform.Application.Queries.GetComparisonHistory;

/// <summary>DG-MON-001: the comparison history for a website, most recent first. The first item is
/// also "the latest comparison" for trend cards.</summary>
public class GetComparisonHistoryRequest : IRequest<ApiResponse<IReadOnlyList<ComparisonSummaryDto>>>
{
    public Guid WebsiteId { get; set; }
    public int Limit { get; set; } = 20;
}

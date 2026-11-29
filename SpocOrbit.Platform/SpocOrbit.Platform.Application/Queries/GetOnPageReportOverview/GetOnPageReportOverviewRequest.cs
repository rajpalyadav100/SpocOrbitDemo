using MediatR;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.OnPageReports;

namespace SpocOrbit.Platform.Application.Queries.GetOnPageReportOverview;

/// <summary>DG-ON-014: Report Center cards: reports by state and export downloads for the optional website and period.</summary>
public class GetOnPageReportOverviewRequest : IRequest<ApiResponse<OnPageReportOverviewDto>>
{
    public Guid? WebsiteId { get; set; }
    public DateTimeOffset? From { get; set; }
    public DateTimeOffset? To { get; set; }
}

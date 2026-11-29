using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Crawl;
using MediatR;

namespace SpocOrbit.Platform.Application.Commands.SetCrawlSchedule;

/// <summary>
/// DG-CRAWL-002: sets the website's crawl schedule frequency (Manual/Daily/Weekly).
/// </summary>
/// <remarks>Deprecated (GAP-09): use PUT websites/{id}/crawl-settings. Kept working; it writes through the same schedule writer.</remarks>
public class SetCrawlScheduleRequest : IRequest<ApiResponse<CrawlScheduleDto>>
{
    public Guid WebsiteId { get; set; }
    public string Frequency { get; set; } = "Manual";
}

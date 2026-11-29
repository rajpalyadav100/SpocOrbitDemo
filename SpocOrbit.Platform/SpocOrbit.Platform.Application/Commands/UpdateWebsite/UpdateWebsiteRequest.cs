using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Websites;
using MediatR;

namespace SpocOrbit.Platform.Application.Commands.UpdateWebsite;

public class UpdateWebsiteRequest : IRequest<ApiResponse<WebsiteSummary>>
{
    public Guid WebsiteId { get; set; }
    public string? Name { get; set; }
    public string? Url { get; set; }
    public string? Status { get; set; }
    /// <summary>"Http" or "JavaScript" (DG-CRAWL-004); null leaves the current mode unchanged.</summary>
    public string? RenderMode { get; set; }
}

using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Websites;
using MediatR;

namespace SpocOrbit.Platform.Application.Queries.GetWebsite;

public class GetWebsiteRequest : IRequest<ApiResponse<WebsiteSummary>>
{
    public Guid WebsiteId { get; set; }
}

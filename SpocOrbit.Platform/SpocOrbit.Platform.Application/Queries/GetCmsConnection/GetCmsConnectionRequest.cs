using MediatR;
using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Cms;

namespace SpocOrbit.Platform.Application.Queries.GetCmsConnection;

/// <summary>BE-ON-015.2: returns one CMS connection (metadata only, never credentials).</summary>
public class GetCmsConnectionRequest : IRequest<ApiResponse<CmsConnectionDto>>
{
    public Guid WebsiteId { get; set; }
    public Guid ConnectionId { get; set; }
}

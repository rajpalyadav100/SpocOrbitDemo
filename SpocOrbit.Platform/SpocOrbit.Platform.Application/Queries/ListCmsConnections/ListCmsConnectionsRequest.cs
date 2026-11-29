using MediatR;
using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Cms;

namespace SpocOrbit.Platform.Application.Queries.ListCmsConnections;

/// <summary>BE-ON-015.2: lists the CMS connections of a website.</summary>
public class ListCmsConnectionsRequest : IRequest<ApiResponse<IReadOnlyList<CmsConnectionDto>>>
{
    public Guid WebsiteId { get; set; }
}

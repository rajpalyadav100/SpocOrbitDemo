using MediatR;
using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Cms;

namespace SpocOrbit.Platform.Application.Commands.UpdateCmsConnection;

/// <summary>BE-ON-015.2: updates connection metadata (name, CMS site address). The connection must be tested again afterwards.</summary>
public class UpdateCmsConnectionRequest : IRequest<ApiResponse<CmsConnectionDto>>
{
    public Guid WebsiteId { get; set; }
    public Guid ConnectionId { get; set; }
    public string Name { get; set; } = "";
    public string SiteIdentifier { get; set; } = "";
}

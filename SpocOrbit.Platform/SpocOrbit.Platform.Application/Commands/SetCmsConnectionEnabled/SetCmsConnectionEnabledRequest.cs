using MediatR;
using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Cms;

namespace SpocOrbit.Platform.Application.Commands.SetCmsConnectionEnabled;

/// <summary>BE-ON-015.2: enables or disables a CMS connection. A disabled connection cannot preview or publish.</summary>
public class SetCmsConnectionEnabledRequest : IRequest<ApiResponse<CmsConnectionDto>>
{
    public Guid WebsiteId { get; set; }
    public Guid ConnectionId { get; set; }
    public bool Enabled { get; set; }
}

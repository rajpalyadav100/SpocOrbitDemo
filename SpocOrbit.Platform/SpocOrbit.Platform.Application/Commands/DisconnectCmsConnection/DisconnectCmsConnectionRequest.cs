using MediatR;
using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Cms;

namespace SpocOrbit.Platform.Application.Commands.DisconnectCmsConnection;

/// <summary>BE-ON-015.2: disconnects a CMS connection. History and audit records are kept.</summary>
public class DisconnectCmsConnectionRequest : IRequest<ApiResponse<object?>>
{
    public Guid WebsiteId { get; set; }
    public Guid ConnectionId { get; set; }
}

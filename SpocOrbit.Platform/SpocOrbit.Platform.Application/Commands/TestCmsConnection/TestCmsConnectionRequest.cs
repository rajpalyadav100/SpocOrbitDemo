using MediatR;
using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Cms;

namespace SpocOrbit.Platform.Application.Commands.TestCmsConnection;

/// <summary>BE-ON-015.3: tests a CMS connection (API availability, authentication, site identity, permissions) and stores the result.</summary>
public class TestCmsConnectionRequest : IRequest<ApiResponse<CmsConnectionDto>>
{
    public Guid WebsiteId { get; set; }
    public Guid ConnectionId { get; set; }
}

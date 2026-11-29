using MediatR;
using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Cms;

namespace SpocOrbit.Platform.Application.Commands.CreateCmsConnection;

/// <summary>BE-ON-015.2: creates a CMS connection for a website. Only non-secret metadata and a credential reference are accepted; the secret itself stays in the secret store.</summary>
public class CreateCmsConnectionRequest : IRequest<ApiResponse<CmsConnectionDto>>
{
    public Guid WebsiteId { get; set; }
    public string Provider { get; set; } = "";
    public string Name { get; set; } = "";
    public string SiteIdentifier { get; set; } = "";
    public string CredentialRef { get; set; } = "";
}

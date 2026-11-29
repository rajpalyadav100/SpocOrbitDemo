using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Websites;
using SpocOrbit.Platform.Application.Behaviours;
using MediatR;

namespace SpocOrbit.Platform.Application.Commands.CreateWebsite;

/// <summary>Adds a website to the caller's organization. AUTH-002: requires a verified email.</summary>
public class CreateWebsiteRequest : IRequest<ApiResponse<WebsiteSummary>>, IRequiresVerifiedEmail
{
    public string Name { get; set; } = string.Empty;
    public string Url { get; set; } = string.Empty;
}

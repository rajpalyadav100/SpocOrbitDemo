using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Crawl;
using MediatR;

namespace SpocOrbit.Platform.Application.Queries.GetOnPageSettings;

/// <summary>DG-ON-017: a website's On-Page SEO Settings (saved values or product defaults), module registry and plan limits.</summary>
public class GetOnPageSettingsRequest : IRequest<ApiResponse<OnPageSettingsDto>>
{
    public Guid WebsiteId { get; set; }
}

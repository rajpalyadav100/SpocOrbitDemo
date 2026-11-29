using MediatR;
using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Cms;

namespace SpocOrbit.Platform.Application.Commands.GenerateCmsPreview;

/// <summary>BE-ON-015.5: generates the exact before/after preview for approved recommendations by reading the live CMS value. Nothing is published.</summary>
public class GenerateCmsPreviewRequest : IRequest<ApiResponse<CmsPreviewResultDto>>
{
    public Guid WebsiteId { get; set; }
    public Guid ConnectionId { get; set; }
    public List<CmsPreviewItemInput> Items { get; set; } = new();
}

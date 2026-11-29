using MediatR;
using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Cms;

namespace SpocOrbit.Platform.Application.Commands.ValidateCmsChanges;

/// <summary>BE-ON-015.6: validates previewed changes (content rules, status, preview freshness) without calling the CMS.</summary>
public class ValidateCmsChangesRequest : IRequest<ApiResponse<IReadOnlyList<CmsValidationItemDto>>>
{
    public Guid WebsiteId { get; set; }
    public List<Guid> ChangeIds { get; set; } = new();
}

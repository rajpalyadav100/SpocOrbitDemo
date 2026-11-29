using MediatR;
using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Cms;

namespace SpocOrbit.Platform.Application.Queries.ListCmsChanges;

/// <summary>BE-ON-015.9: lists the change applications of a website (optionally by status).</summary>
public class ListCmsChangesRequest : IRequest<ApiResponse<PagedResult<CmsChangeDto>>>
{
    public Guid WebsiteId { get; set; }
    public string? Status { get; set; }
    public int PageNumber { get; set; } = 1;
    public int PageSize { get; set; } = 10;
}

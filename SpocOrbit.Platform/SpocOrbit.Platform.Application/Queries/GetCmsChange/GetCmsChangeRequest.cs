using MediatR;
using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Cms;

namespace SpocOrbit.Platform.Application.Queries.GetCmsChange;

/// <summary>BE-ON-015.5/4.9: returns one change application with its before/after values, difference, status and results (also serves the preview route).</summary>
public class GetCmsChangeRequest : IRequest<ApiResponse<CmsChangeDto>>
{
    public Guid WebsiteId { get; set; }
    public Guid ChangeId { get; set; }
}

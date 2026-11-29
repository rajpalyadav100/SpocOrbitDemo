using MediatR;
using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Cms;

namespace SpocOrbit.Platform.Application.Queries.GetCmsChangeStatus;

/// <summary>BE-ON-015.9: publishing status and batch progress of one change.</summary>
public class GetCmsChangeStatusRequest : IRequest<ApiResponse<CmsChangeStatusDto>>
{
    public Guid WebsiteId { get; set; }
    public Guid ChangeId { get; set; }
}

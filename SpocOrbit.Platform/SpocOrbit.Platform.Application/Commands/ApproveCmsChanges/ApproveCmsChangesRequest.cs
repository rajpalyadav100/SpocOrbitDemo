using MediatR;
using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Cms;

namespace SpocOrbit.Platform.Application.Commands.ApproveCmsChanges;

/// <summary>BE-ON-015.7: grants explicit approval to the exact previewed changes (preview version = change hash). Approval alone never publishes.</summary>
public class ApproveCmsChangesRequest : IRequest<ApiResponse<CmsApprovalDto>>
{
    public Guid WebsiteId { get; set; }
    public List<CmsApprovalItemInput> Items { get; set; } = new();
    public bool Confirmed { get; set; }
}

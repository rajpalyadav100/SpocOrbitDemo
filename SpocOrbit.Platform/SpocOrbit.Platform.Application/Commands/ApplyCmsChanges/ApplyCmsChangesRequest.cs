using MediatR;
using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Cms;

namespace SpocOrbit.Platform.Application.Commands.ApplyCmsChanges;

/// <summary>BE-ON-015.8: queues approved changes for publishing. Accepts only an approval reference and change ids (never values). Honours an idempotency key.</summary>
public class ApplyCmsChangesRequest : IRequest<ApiResponse<CmsApplyResultDto>>
{
    public Guid WebsiteId { get; set; }
    public Guid ApprovalId { get; set; }
    public List<Guid> ChangeIds { get; set; } = new();
    public string? IdempotencyKey { get; set; }
}

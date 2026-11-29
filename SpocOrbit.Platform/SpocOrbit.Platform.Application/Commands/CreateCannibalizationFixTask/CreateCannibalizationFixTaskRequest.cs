using MediatR;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Keywords;

namespace SpocOrbit.Platform.Application.Commands.CreateCannibalizationFixTask;

/// <summary>BE-ON-010.5: creates (idempotently) the Fix Center review item for a candidate. Advisory only: no website content, canonical or page is changed.</summary>
public class CreateCannibalizationFixTaskRequest : IRequest<ApiResponse<CannibalizationFixTaskDto>>
{
    public Guid WebsiteId { get; set; }
    public Guid CandidateId { get; set; }
    public string? Note { get; set; }
    public Guid? AssigneeUserId { get; set; }
}

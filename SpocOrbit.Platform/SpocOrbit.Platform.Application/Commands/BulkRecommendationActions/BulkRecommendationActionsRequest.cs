using MediatR;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Recommendations;

namespace SpocOrbit.Platform.Application.Commands.BulkRecommendationActions;

/// <summary>BE-ON-011.8: approve, dismiss, change priority or change status for selected recommendations. Each id is validated against the tenant and website and processed on its own; one result per id is returned.</summary>
public class BulkRecommendationActionsRequest : IRequest<ApiResponse<BulkRecommendationResultDto>>
{
    public Guid WebsiteId { get; set; }
    public string Action { get; set; } = string.Empty;
    public List<Guid> Ids { get; set; } = new();
    public string? Priority { get; set; }
    public string? Status { get; set; }

    /// <summary>GAP-31: optional Idempotency-Key header; a retry with the same key and payload returns the first result.</summary>
    public string? IdempotencyKey { get; set; }
}

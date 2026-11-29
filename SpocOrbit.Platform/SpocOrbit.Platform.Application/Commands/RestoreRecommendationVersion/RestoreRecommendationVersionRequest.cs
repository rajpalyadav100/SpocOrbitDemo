using MediatR;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Recommendations;

namespace SpocOrbit.Platform.Application.Commands.RestoreRecommendationVersion;

/// <summary>BE-ON-011.5: restores historical content as a NEW current version; the historical version is never changed.</summary>
public class RestoreRecommendationVersionRequest : IRequest<ApiResponse<RecommendationDetailDto>>
{
    public Guid WebsiteId { get; set; }
    public Guid Id { get; set; }
    public Guid VersionId { get; set; }

    /// <summary>GAP-31: optional Idempotency-Key header; a retry with the same key and payload returns the first result.</summary>
    public string? IdempotencyKey { get; set; }
}

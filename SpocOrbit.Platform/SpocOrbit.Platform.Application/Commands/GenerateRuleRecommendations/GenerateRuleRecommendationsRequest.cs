using MediatR;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Recommendations;

namespace SpocOrbit.Platform.Application.Commands.GenerateRuleRecommendations;

/// <summary>BE-ON-011.1: deterministically generates recommendations from the open findings and page facts of a completed audit. Idempotent: existing records are preserved, never duplicated.</summary>
public class GenerateRuleRecommendationsRequest : IRequest<ApiResponse<GenerateRuleRecommendationsResultDto>>
{
    public Guid WebsiteId { get; set; }
    public Guid AuditId { get; set; }

    /// <summary>GAP-31: optional Idempotency-Key header; a retry with the same key and payload returns the first result.</summary>
    public string? IdempotencyKey { get; set; }
}

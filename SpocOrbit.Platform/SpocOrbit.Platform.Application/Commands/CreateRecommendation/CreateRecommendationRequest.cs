using MediatR;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Recommendations;

namespace SpocOrbit.Platform.Application.Commands.CreateRecommendation;

/// <summary>BE-ON-011.2: creates a recommendation (also how a generated AI suggestion is saved: pass aiSuggestion). The server sets the source (never Rule) and the start status must be Pending or InReview.</summary>
public class CreateRecommendationRequest : IRequest<ApiResponse<RecommendationDetailDto>>
{
    public Guid WebsiteId { get; set; }
    public Guid? AuditId { get; set; }
    public string PageUrl { get; set; } = string.Empty;
    public string Type { get; set; } = string.Empty;
    public string Priority { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string? Notes { get; set; }
    public string? Status { get; set; }
    public Guid? AssigneeId { get; set; }
    public List<string>? Tags { get; set; }
    public bool CreateFixTask { get; set; }
    public List<Guid>? EvidenceIds { get; set; }
    public List<Guid>? IssueIds { get; set; }
    public AiSuggestionInput? AiSuggestion { get; set; }

    /// <summary>GAP-31: optional Idempotency-Key header; a retry with the same key and payload returns the first result.</summary>
    public string? IdempotencyKey { get; set; }
}

using MediatR;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Recommendations;

namespace SpocOrbit.Platform.Application.Commands.UpdateRecommendation;

/// <summary>BE-ON-011.2: replaces the editable content of a Pending/InReview recommendation and appends a new version. A status change must be an allowed transition, and approving or dismissing needs an owner or admin.</summary>
public class UpdateRecommendationRequest : IRequest<ApiResponse<RecommendationDetailDto>>
{
    public Guid WebsiteId { get; set; }
    public Guid Id { get; set; }
    public string? Type { get; set; }
    public string? Priority { get; set; }
    public string Title { get; set; } = string.Empty;
    public string? Notes { get; set; }
    public string? Status { get; set; }
    public Guid? AssigneeId { get; set; }
    public List<string>? Tags { get; set; }
    public bool CreateFixTask { get; set; }
    public List<Guid>? EvidenceIds { get; set; }
    public List<Guid>? IssueIds { get; set; }
    public AiSuggestionInput? AiSuggestion { get; set; }
}

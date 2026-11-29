using MediatR;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Recommendations;

namespace SpocOrbit.Platform.Application.Commands.GenerateAiSuggestion;

/// <summary>BE-ON-011.3: generates an AI SUGGESTION (isSuggestion is always true). Nothing is saved, approved or published; saving is a separate create/update. Entitlement is checked before the provider call; a retry with the same idempotency key is not charged again.</summary>
public class GenerateAiSuggestionRequest : IRequest<ApiResponse<AiGenerateResultDto>>
{
    public Guid WebsiteId { get; set; }
    public Guid? AuditId { get; set; }
    public string Type { get; set; } = string.Empty;
    public string PageUrl { get; set; } = string.Empty;
    public List<string>? Keywords { get; set; }
    public string? Context { get; set; }
    public string? Prompt { get; set; }
    public string? Tone { get; set; }
    public string? Length { get; set; }
    public bool IncludePageFacts { get; set; } = true;
    public Guid? RecommendationId { get; set; }
    public string? IdempotencyKey { get; set; }
}

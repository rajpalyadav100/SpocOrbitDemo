using MediatR;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Keywords;

namespace SpocOrbit.Platform.Application.Queries.SearchKeywords;

/// <summary>BE-ON-010.1: searches the organization's shared keyword library (no second keyword store).</summary>
public class SearchKeywordsRequest : IRequest<ApiResponse<IReadOnlyList<KeywordSuggestionDto>>>
{
    public Guid WebsiteId { get; set; }
    public string Query { get; set; } = string.Empty;
}

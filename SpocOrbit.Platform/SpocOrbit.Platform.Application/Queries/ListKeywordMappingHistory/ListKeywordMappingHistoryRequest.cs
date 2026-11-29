using MediatR;
using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Keywords;

namespace SpocOrbit.Platform.Application.Queries.ListKeywordMappingHistory;

/// <summary>BE-ON-010.7: paged mapping history (action, previous/new keyword and role, who, when), optionally for one page.</summary>
public class ListKeywordMappingHistoryRequest : IRequest<ApiResponse<PagedResult<KeywordMappingHistoryDto>>>
{
    public Guid WebsiteId { get; set; }
    public string? PageUrl { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 10;
}

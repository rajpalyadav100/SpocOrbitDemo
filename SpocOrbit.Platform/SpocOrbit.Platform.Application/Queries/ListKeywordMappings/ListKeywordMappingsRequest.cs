using MediatR;
using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Keywords;

namespace SpocOrbit.Platform.Application.Queries.ListKeywordMappings;

/// <summary>BE-ON-010.1: server-side paged, filtered mapping grid (one row per page with its primary and secondary keywords and any available metrics).</summary>
public class ListKeywordMappingsRequest : IRequest<ApiResponse<PagedResult<KeywordPageMappingDto>>>
{
    public Guid WebsiteId { get; set; }
    public string? Search { get; set; }
    public string? Status { get; set; }
    public string? Intent { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 10;
}

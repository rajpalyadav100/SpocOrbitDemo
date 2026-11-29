using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Fixes;
using SpocOrbit.Platform.Domain.Constants;
using MediatR;

namespace SpocOrbit.Platform.Application.Queries.ListFixGroups;

/// <summary>BE-FIX-001: one row per rule that has current problems, with its typical confidence and review need.
/// Multi-value filters are comma-separated.</summary>
public class ListFixGroupsRequest : IRequest<ApiResponse<PagedResult<FixGroupListItemDto>>>
{
    public Guid? WebsiteId { get; set; }
    public string? Category { get; set; }
    public string? Confidence { get; set; }
    public string? FixType { get; set; }
    public string? Review { get; set; }
    public string? Q { get; set; }
    /// <summary>Keys: problemCount (default, descending), severity, confidence, rule, elements; prefix - for descending.</summary>
    public string? Sort { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = PlatformDefaults.DefaultPageSize;
}

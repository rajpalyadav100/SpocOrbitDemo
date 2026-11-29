using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Fixes;
using SpocOrbit.Platform.Domain.Constants;
using MediatR;

namespace SpocOrbit.Platform.Application.Queries.GetFixGroup;

/// <summary>BE-FIX-001: rule-level guidance plus a page of the current problems for that rule. No per-problem generation
/// happens here, so large groups stay cheap.</summary>
public class GetFixGroupRequest : IRequest<ApiResponse<FixGroupDetailDto>>
{
    public string RuleCode { get; set; } = string.Empty;
    public Guid? WebsiteId { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = PlatformDefaults.DefaultPageSize;
}

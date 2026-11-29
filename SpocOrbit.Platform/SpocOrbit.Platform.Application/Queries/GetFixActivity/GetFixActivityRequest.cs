using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Fixes;
using SpocOrbit.Platform.Domain.Constants;
using SpocOrbit.Platform.Domain.Enum;
using MediatR;

namespace SpocOrbit.Platform.Application.Queries.GetFixActivity;

/// <summary>BE-FIX-001: the audit events of a problem's fingerprint, newest first. Text is server-generated and never
/// contains note text or code.</summary>
public class GetFixActivityRequest : IRequest<ApiResponse<PagedResult<FixActivityDto>>>
{
    public ProblemSource Source { get; set; }
    public Guid FindingId { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = PlatformDefaults.DefaultPageSize;
}

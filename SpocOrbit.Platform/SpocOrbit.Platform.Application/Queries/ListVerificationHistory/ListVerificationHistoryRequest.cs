using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Verification;
using SpocOrbit.Platform.Domain.Constants;
using SpocOrbit.Platform.Domain.Enum;
using MediatR;

namespace SpocOrbit.Platform.Application.Queries.ListVerificationHistory;

/// <summary>BE-FIX-002: the verification runs of a problem (same website and fingerprint), newest first. Replaces the v1 list.</summary>
public class ListVerificationHistoryRequest : IRequest<ApiResponse<PagedResult<VerificationRunDto>>>
{
    public ProblemSource Source { get; set; }
    public Guid FindingId { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = PlatformDefaults.DefaultPageSize;
}

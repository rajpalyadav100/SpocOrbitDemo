using MediatR;
using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Performance;

namespace SpocOrbit.Platform.Application.Queries.GetPerformancePage;

/// <summary>DG-ON-012.F1.7: one page's performance detail: every metric of Mobile and Desktop, Lab and Field, with explicit unavailable states, plus issue and recommendation counts.</summary>
public class GetPerformancePageRequest : IRequest<ApiResponse<PerformancePageDetailDto>>
{
    public Guid WebsiteId { get; set; }
    public Guid PageId { get; set; }
    public Guid? AuditId { get; set; }
}

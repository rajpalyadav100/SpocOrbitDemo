using MediatR;
using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Performance;

namespace SpocOrbit.Platform.Application.Queries.GetPerformanceFixItemGuide;

/// <summary>DG-ON-012.F2.3: the technical implementation guide of a checklist item (guidance only; nothing is applied to the website).</summary>
public class GetPerformanceFixItemGuideRequest : IRequest<ApiResponse<FixItemGuideDto>>
{
    public Guid WebsiteId { get; set; }
    public Guid PlanId { get; set; }
    public Guid ItemId { get; set; }
}

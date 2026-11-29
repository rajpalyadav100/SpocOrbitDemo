using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Monitoring;
using MediatR;

namespace SpocOrbit.Platform.Application.Queries.GetComparisonDetail;

public class GetComparisonDetailRequest : IRequest<ApiResponse<ComparisonDetailDto>>
{
    public Guid WebsiteId { get; set; }
    public Guid ComparisonId { get; set; }
    public string? Classification { get; set; }
}

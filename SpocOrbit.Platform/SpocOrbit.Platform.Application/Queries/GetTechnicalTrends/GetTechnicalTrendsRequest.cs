using MediatR;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Technical;

namespace SpocOrbit.Platform.Application.Queries.GetTechnicalTrends;

/// <summary>DG-ON-004: issue totals of the last <see cref="Take"/> evaluated audits of a website, oldest first.</summary>
public class GetTechnicalTrendsRequest : IRequest<ApiResponse<IReadOnlyList<TechnicalTrendPointDto>>>
{
    public Guid WebsiteId { get; set; }
    public int Take { get; set; } = 6;
}

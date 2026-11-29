using MediatR;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Technical;

namespace SpocOrbit.Platform.Application.Queries.ListTechnicalRuns;

/// <summary>DG-ON-004: the most recent evaluated audits of a website (Recent Audit Runs), newest first.</summary>
public class ListTechnicalRunsRequest : IRequest<ApiResponse<IReadOnlyList<TechnicalRunDto>>>
{
    public Guid WebsiteId { get; set; }
    public int Limit { get; set; } = 5;
}

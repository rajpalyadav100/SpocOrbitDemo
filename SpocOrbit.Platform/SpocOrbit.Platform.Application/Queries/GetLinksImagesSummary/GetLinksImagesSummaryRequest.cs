using MediatR;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.LinksImages;

namespace SpocOrbit.Platform.Application.Queries.GetLinksImagesSummary;

/// <summary>DG-ON-007: Internal Link &amp; Image dashboard of an audit: link/image totals, issue and link distributions and key insights ("NotEvaluated" when the audit has no analysis).</summary>
public class GetLinksImagesSummaryRequest : IRequest<ApiResponse<LinksImagesSummaryDto>>
{
    public Guid WebsiteId { get; set; }
    public Guid AuditId { get; set; }
}

using MediatR;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Keywords;

namespace SpocOrbit.Platform.Application.Queries.GetKeywordMappingSummary;

/// <summary>BE-ON-010: dashboard metrics for the website (pages analyzed in the selected audit, pages mapped, keywords, candidates, distributions, insights).</summary>
public class GetKeywordMappingSummaryRequest : IRequest<ApiResponse<KeywordMappingSummaryDto>>
{
    public Guid WebsiteId { get; set; }
    public Guid? AuditId { get; set; }
}

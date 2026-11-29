using MediatR;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Keywords;

namespace SpocOrbit.Platform.Application.Queries.GetCannibalizationCandidate;

/// <summary>BE-ON-010.5: candidate detail with its evidence, recommendations and review history. 404 for another tenant's or website's candidate.</summary>
public class GetCannibalizationCandidateRequest : IRequest<ApiResponse<CannibalizationDetailDto>>
{
    public Guid WebsiteId { get; set; }
    public Guid CandidateId { get; set; }
}

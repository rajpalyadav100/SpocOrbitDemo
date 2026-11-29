using MediatR;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Keywords;

namespace SpocOrbit.Platform.Application.Queries.GetCannibalizationEvidence;

/// <summary>BE-ON-010.4/.6: comparison evidence (signals, competing pages, content similarity pairs, advisory recommendations and heuristic limitations) of a candidate.</summary>
public class GetCannibalizationEvidenceRequest : IRequest<ApiResponse<CannibalizationEvidenceDto>>
{
    public Guid WebsiteId { get; set; }
    public Guid CandidateId { get; set; }
}

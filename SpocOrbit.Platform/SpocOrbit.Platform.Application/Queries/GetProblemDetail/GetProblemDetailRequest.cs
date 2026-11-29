using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Problems;
using SpocOrbit.Platform.Domain.Enum;
using MediatR;

namespace SpocOrbit.Platform.Application.Queries.GetProblemDetail;

public class GetProblemDetailRequest : IRequest<ApiResponse<ProblemDetailDto>>
{
    public ProblemSource Source { get; set; }
    public Guid FindingId { get; set; }
}

using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Domain.Enum;
using MediatR;

namespace SpocOrbit.Platform.Application.Commands.RecordFixCopy;

/// <summary>BE-FIX-001: a user copied a code example. Client-reported, audited without the code itself, and
/// de-duplicated per user, example and minute.</summary>
public class RecordFixCopyRequest : IRequest<ApiResponse<bool>>
{
    public ProblemSource Source { get; set; }
    public Guid FindingId { get; set; }
    public Guid RecommendationId { get; set; }
    public string CodeExampleId { get; set; } = string.Empty;
}

using MediatR;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Recommendations;

namespace SpocOrbit.Platform.Application.Queries.GetPageEvidence;

/// <summary>BE-ON-011.6: evidence and findings for a page that has no recommendation yet (the create form). The URL must be on the website's domain.</summary>
public class GetPageEvidenceRequest : IRequest<ApiResponse<RecEvidenceDto>>
{
    public Guid WebsiteId { get; set; }
    public string PageUrl { get; set; } = string.Empty;
    public Guid? AuditId { get; set; }
}

using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Seo;
using SpocOrbit.Platform.Domain.Enum;
using MediatR;

namespace SpocOrbit.Platform.Application.Queries.ListSeoFindings;

public class ListSeoFindingsRequest : IRequest<ApiResponse<SeoFindingsResponse>>
{
    public Guid WebsiteId { get; set; }
    public SeoCategory? Category { get; set; }
    public SeoSeverity? Severity { get; set; }
    public FindingStatus? Status { get; set; }
}

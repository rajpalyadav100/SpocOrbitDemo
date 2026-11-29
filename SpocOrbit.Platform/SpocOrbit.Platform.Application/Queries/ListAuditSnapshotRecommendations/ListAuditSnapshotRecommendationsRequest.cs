using MediatR;
using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.AuditHistory;
using SpocOrbit.Platform.Application.Models.BaseResponse;

namespace SpocOrbit.Platform.Application.Queries.ListAuditSnapshotRecommendations;

/// <summary>DG-ON-013 F1.3: fix recommendations that belong to the issues stored in a snapshot (matched by fingerprint).</summary>
public class ListAuditSnapshotRecommendationsRequest : IRequest<ApiResponse<PagedResult<SnapshotRecommendationDto>>>
{
    public Guid WebsiteId { get; set; }
    public Guid SnapshotId { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 25;
}

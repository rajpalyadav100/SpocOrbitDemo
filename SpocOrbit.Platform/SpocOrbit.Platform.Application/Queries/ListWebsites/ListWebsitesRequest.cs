using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Websites;
using MediatR;

namespace SpocOrbit.Platform.Application.Queries.ListWebsites;

/// <summary>Lists websites for the caller's active organization.</summary>
public class ListWebsitesRequest : IRequest<ApiResponse<IReadOnlyList<WebsiteSummary>>>
{
    public bool IncludeArchived { get; set; }
}

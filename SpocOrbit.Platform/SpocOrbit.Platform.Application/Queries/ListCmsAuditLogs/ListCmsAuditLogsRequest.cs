using MediatR;
using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Cms;

namespace SpocOrbit.Platform.Application.Queries.ListCmsAuditLogs;

/// <summary>BE-ON-015.13: the organization-scoped CMS audit history of a website (optionally one change or action).</summary>
public class ListCmsAuditLogsRequest : IRequest<ApiResponse<PagedResult<CmsAuditEntryDto>>>
{
    public Guid WebsiteId { get; set; }
    public Guid? ChangeId { get; set; }
    public string? Action { get; set; }
    public int PageNumber { get; set; } = 1;
    public int PageSize { get; set; } = 20;
}

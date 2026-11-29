using MediatR;
using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.StructuredData;

namespace SpocOrbit.Platform.Application.Queries.ListStructuredDataPages;

/// <summary>BE-ON-009: pages of an audit that contain structured data (entity count, schema types, parsing and validation status, issue count); filters and paging are server-side.</summary>
public class ListStructuredDataPagesRequest : IRequest<ApiResponse<PagedResult<StructuredDataPageDto>>>
{
    public Guid WebsiteId { get; set; }
    public Guid AuditId { get; set; }
    public string? Search { get; set; }
    public string? SchemaType { get; set; }
    public string? ParsingStatus { get; set; }
    public string? ValidationStatus { get; set; }
    public string? SortBy { get; set; }
    public string? SortDirection { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 10;
}

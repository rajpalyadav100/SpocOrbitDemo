using MediatR;
using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.LinksImages;

namespace SpocOrbit.Platform.Application.Queries.ListLinksImagesImages;

/// <summary>DG-ON-007: image occurrences of an audit with image URL / referring page search, alt-text status, format, size, validation-status and issue filters, sorting and paging (server-side).</summary>
public class ListLinksImagesImagesRequest : IRequest<ApiResponse<PagedResult<LinksImagesImageDto>>>
{
    public Guid WebsiteId { get; set; }
    public Guid AuditId { get; set; }
    public string? Search { get; set; }
    public string? AltStatus { get; set; }
    public string? Format { get; set; }
    public long? MinBytes { get; set; }
    public long? MaxBytes { get; set; }
    public string? ValidationStatus { get; set; }
    public string? Issue { get; set; }
    public string? SortBy { get; set; }
    public string? SortDirection { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 10;
}

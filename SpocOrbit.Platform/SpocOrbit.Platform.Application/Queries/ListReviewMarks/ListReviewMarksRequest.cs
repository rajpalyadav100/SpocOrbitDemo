using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Fixes;
using SpocOrbit.Platform.Domain.Constants;
using MediatR;

namespace SpocOrbit.Platform.Application.Queries.ListReviewMarks;

/// <summary>BE-FIX-001: review marks of the organization, newest first. <c>Assignee</c> is <c>me</c> or a user id.</summary>
public class ListReviewMarksRequest : IRequest<ApiResponse<PagedResult<ReviewMarkListItemDto>>>
{
    public Guid? WebsiteId { get; set; }
    public string? Assignee { get; set; }
    public string? State { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = PlatformDefaults.DefaultPageSize;
}

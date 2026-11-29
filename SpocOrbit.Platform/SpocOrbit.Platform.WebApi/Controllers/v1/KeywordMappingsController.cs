using Asp.Versioning;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SpocOrbit.Platform.Application.Commands.ArchiveKeywordMapping;
using SpocOrbit.Platform.Application.Commands.CreateKeywordMapping;
using SpocOrbit.Platform.Application.Commands.UpdateKeywordMapping;
using SpocOrbit.Platform.Application.Queries.GetKeywordMapping;
using SpocOrbit.Platform.Application.Queries.GetKeywordMappingSummary;
using SpocOrbit.Platform.Application.Queries.ListKeywordMappingHistory;
using SpocOrbit.Platform.Application.Queries.ListKeywordMappings;
using SpocOrbit.Platform.Application.Queries.SearchKeywords;

namespace SpocOrbit.Platform.WebApi.Controllers.v1;

/// <summary>
/// Keyword mapping for website pages (BE-ON-010). Tenant-scoped: the website must belong to the caller's organization (404 otherwise) and the tenant
/// comes only from the JWT. Keywords come from the organization's shared keyword library. A page has at most one active primary keyword (409 on a
/// second one or a duplicate keyword). Keyword metrics are returned only when an authorized provider supplies them; otherwise they are unavailable.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/websites/{websiteId:guid}/keyword-mappings")]
[Authorize]
public sealed class KeywordMappingsController : ControllerBase
{
    private ISender? _mediator;
    private ISender Mediator => _mediator ??= HttpContext.RequestServices.GetRequiredService<ISender>();

    /// <summary>Body of the create call.</summary>
    public sealed record CreateMappingBody(string PageUrl, string Keyword, string MappingType, string? Source, string? SearchIntent);

    /// <summary>Body of the update call; omitted fields are unchanged.</summary>
    public sealed record UpdateMappingBody(string? Keyword, string? MappingType, string? SearchIntent);

    /// <summary>Dashboard metrics for the website; <c>auditId</c> selects the audit run for "Pages Analyzed" (default: latest completed audit).</summary>
    [HttpGet("summary")]
    public async Task<IActionResult> Summary(Guid websiteId, [FromQuery] Guid? auditId, CancellationToken ct) =>
        Ok(await Mediator.Send(new GetKeywordMappingSummaryRequest { WebsiteId = websiteId, AuditId = auditId }, ct).ConfigureAwait(false));

    /// <summary>Searches the organization's shared keyword library.</summary>
    [HttpGet("search")]
    public async Task<IActionResult> Search(Guid websiteId, [FromQuery] string? q, CancellationToken ct) =>
        Ok(await Mediator.Send(new SearchKeywordsRequest { WebsiteId = websiteId, Query = q ?? string.Empty }, ct).ConfigureAwait(false));

    /// <summary>Mapping history (who changed what and when), newest first, optionally for one page.</summary>
    [HttpGet("history")]
    public async Task<IActionResult> History(Guid websiteId, [FromQuery] string? pageUrl, CancellationToken ct,
        [FromQuery] int pageNumber = 1, [FromQuery] int pageSize = 10) =>
        Ok(await Mediator.Send(new ListKeywordMappingHistoryRequest { WebsiteId = websiteId, PageUrl = pageUrl, Page = pageNumber, PageSize = pageSize }, ct)
            .ConfigureAwait(false));

    /// <summary>Server-side paged mapping grid: one row per page with primary and secondary keywords. Filters: search, status (default Active), intent.</summary>
    [HttpGet]
    public async Task<IActionResult> List(Guid websiteId, [FromQuery] string? search, [FromQuery] string? status, [FromQuery] string? intent,
        CancellationToken ct, [FromQuery] int pageNumber = 1, [FromQuery] int pageSize = 10) =>
        Ok(await Mediator.Send(new ListKeywordMappingsRequest
        {
            WebsiteId = websiteId, Search = search, Status = status, Intent = intent, Page = pageNumber, PageSize = pageSize
        }, ct).ConfigureAwait(false));

    /// <summary>The page (with all its keywords) that a mapping belongs to.</summary>
    [HttpGet("{mappingId:guid}")]
    public async Task<IActionResult> Get(Guid websiteId, Guid mappingId, CancellationToken ct) =>
        Ok(await Mediator.Send(new GetKeywordMappingRequest { WebsiteId = websiteId, MappingId = mappingId }, ct).ConfigureAwait(false));

    /// <summary>Assigns a primary or secondary keyword to a page of the website.</summary>
    [HttpPost]
    public async Task<IActionResult> Create(Guid websiteId, [FromBody] CreateMappingBody body, CancellationToken ct) =>
        StatusCode(StatusCodes.Status201Created, await Mediator.Send(new CreateKeywordMappingRequest
        {
            WebsiteId = websiteId, PageUrl = body.PageUrl, Keyword = body.Keyword, MappingType = body.MappingType, Source = body.Source, SearchIntent = body.SearchIntent
        }, ct).ConfigureAwait(false));

    /// <summary>Changes the keyword, role and/or intent of a mapping.</summary>
    [HttpPut("{mappingId:guid}")]
    public async Task<IActionResult> Update(Guid websiteId, Guid mappingId, [FromBody] UpdateMappingBody body, CancellationToken ct) =>
        Ok(await Mediator.Send(new UpdateKeywordMappingRequest
        {
            WebsiteId = websiteId, MappingId = mappingId, Keyword = body.Keyword, MappingType = body.MappingType, SearchIntent = body.SearchIntent
        }, ct).ConfigureAwait(false));

    /// <summary>Archives a mapping (kept for history, not hard-deleted). Idempotent.</summary>
    [HttpDelete("{mappingId:guid}")]
    public async Task<IActionResult> Archive(Guid websiteId, Guid mappingId, CancellationToken ct) =>
        Ok(await Mediator.Send(new ArchiveKeywordMappingRequest { WebsiteId = websiteId, MappingId = mappingId }, ct).ConfigureAwait(false));
}

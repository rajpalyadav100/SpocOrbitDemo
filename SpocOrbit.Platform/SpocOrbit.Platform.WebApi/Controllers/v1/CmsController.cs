using Asp.Versioning;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using SpocOrbit.Platform.Application.Commands.ApplyCmsChanges;
using SpocOrbit.Platform.Application.Commands.ApproveCmsChanges;
using SpocOrbit.Platform.Application.Commands.CreateCmsConnection;
using SpocOrbit.Platform.Application.Commands.DisconnectCmsConnection;
using SpocOrbit.Platform.Application.Commands.GenerateCmsPreview;
using SpocOrbit.Platform.Application.Commands.RollbackCmsChange;
using SpocOrbit.Platform.Application.Commands.SetCmsConnectionEnabled;
using SpocOrbit.Platform.Application.Commands.TestCmsConnection;
using SpocOrbit.Platform.Application.Commands.UpdateCmsConnection;
using SpocOrbit.Platform.Application.Commands.ValidateCmsChanges;
using SpocOrbit.Platform.Application.Models.Cms;
using SpocOrbit.Platform.Application.Queries.GetCmsChange;
using SpocOrbit.Platform.Application.Queries.GetCmsChangeStatus;
using SpocOrbit.Platform.Application.Queries.GetCmsConnection;
using SpocOrbit.Platform.Application.Queries.ListCmsAuditLogs;
using SpocOrbit.Platform.Application.Queries.ListCmsChanges;
using SpocOrbit.Platform.Application.Queries.ListCmsConnections;
using SpocOrbit.Platform.Application.Queries.ListCmsEligibleRecommendations;
using SpocOrbit.Platform.Application.Queries.ListCmsProviders;

namespace SpocOrbit.Platform.WebApi.Controllers.v1;

/// <summary>
/// BE-ON-015: CMS/website change application, website-scoped like the other On-Page SEO modules (<c>/websites/{websiteId}/cms</c>). The tenant always comes
/// from the JWT; another tenant's website, connection, recommendation or change is reported as 404. Reads need OrgMember; connection management, preview,
/// approval, publishing and rollback need OrgAdmin. Nothing is published without an explicit approval, and apply accepts only an approval reference.
/// The whole feature can be switched off with "Cms:Enabled" (403 when disabled).
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/websites/{websiteId:guid}/cms")]
[Authorize(Policy = "OrgMember")]
public sealed class CmsController : ControllerBase
{
    private ISender? _mediator;
    private ISender Mediator => _mediator ??= HttpContext.RequestServices.GetRequiredService<ISender>();

    /// <summary>Body of create connection. The secret is never part of it: only a reference to a credential held in the secret store.</summary>
    public sealed record CmsConnectionBody(string Provider, string Name, string SiteIdentifier, string CredentialRef);

    /// <summary>Body of update connection metadata.</summary>
    public sealed record CmsConnectionUpdateBody(string Name, string SiteIdentifier);

    /// <summary>Body of the preview call.</summary>
    public sealed record CmsPreviewBody(Guid ConnectionId, List<CmsPreviewItemInput>? Items);

    /// <summary>Body of the validate call.</summary>
    public sealed record CmsValidateBody(List<Guid>? ChangeIds);

    /// <summary>Body of the approve call: the exact previewed changes (change id + preview version) and the explicit confirmation.</summary>
    public sealed record CmsApproveBody(List<CmsApprovalItemInput>? Items, bool Confirmed);

    /// <summary>Body of the apply call: an approval reference and change ids only (never values).</summary>
    public sealed record CmsApplyBody(Guid ApprovalId, List<Guid>? ChangeIds);

    /// <summary>Body of the rollback call.</summary>
    public sealed record CmsRollbackBody(bool Confirmed);

    // ---- providers and connections ----

    /// <summary>Lists the registered CMS providers and their capabilities (supported fields, rollback).</summary>
    [HttpGet("providers")]
    public async Task<IActionResult> Providers(Guid websiteId, CancellationToken ct) =>
        Ok(await Mediator.Send(new ListCmsProvidersRequest(), ct).ConfigureAwait(false));

    /// <summary>Lists the CMS connections of the website (metadata only; credentials are never returned).</summary>
    [HttpGet("connections")]
    public async Task<IActionResult> Connections(Guid websiteId, CancellationToken ct) =>
        Ok(await Mediator.Send(new ListCmsConnectionsRequest { WebsiteId = websiteId }, ct).ConfigureAwait(false));

    /// <summary>Creates a CMS connection from a credential reference. Owner/admin only.</summary>
    [HttpPost("connections")]
    [Authorize(Policy = "OrgAdmin")]
    public async Task<IActionResult> CreateConnection(Guid websiteId, [FromBody] CmsConnectionBody body, CancellationToken ct) =>
        Ok(await Mediator.Send(new CreateCmsConnectionRequest
        {
            WebsiteId = websiteId, Provider = body.Provider, Name = body.Name, SiteIdentifier = body.SiteIdentifier, CredentialRef = body.CredentialRef
        }, ct).ConfigureAwait(false));

    /// <summary>One CMS connection.</summary>
    [HttpGet("connections/{connectionId:guid}")]
    public async Task<IActionResult> Connection(Guid websiteId, Guid connectionId, CancellationToken ct) =>
        Ok(await Mediator.Send(new GetCmsConnectionRequest { WebsiteId = websiteId, ConnectionId = connectionId }, ct).ConfigureAwait(false));

    /// <summary>Updates connection metadata (name, CMS address); the connection must be tested again. Owner/admin only.</summary>
    [HttpPut("connections/{connectionId:guid}")]
    [Authorize(Policy = "OrgAdmin")]
    public async Task<IActionResult> UpdateConnection(Guid websiteId, Guid connectionId, [FromBody] CmsConnectionUpdateBody body, CancellationToken ct) =>
        Ok(await Mediator.Send(new UpdateCmsConnectionRequest { WebsiteId = websiteId, ConnectionId = connectionId, Name = body.Name, SiteIdentifier = body.SiteIdentifier }, ct).ConfigureAwait(false));

    /// <summary>Tests the connection through the provider adapter (availability, authentication, site identity, permissions). Owner/admin only.</summary>
    [HttpPost("connections/{connectionId:guid}/test")]
    [Authorize(Policy = "OrgAdmin")]
    [EnableRateLimiting("expensive")]
    public async Task<IActionResult> TestConnection(Guid websiteId, Guid connectionId, CancellationToken ct) =>
        Ok(await Mediator.Send(new TestCmsConnectionRequest { WebsiteId = websiteId, ConnectionId = connectionId }, ct).ConfigureAwait(false));

    /// <summary>Disables the connection (no preview or publishing until it is enabled and tested again). Owner/admin only.</summary>
    [HttpPost("connections/{connectionId:guid}/disable")]
    [Authorize(Policy = "OrgAdmin")]
    public async Task<IActionResult> DisableConnection(Guid websiteId, Guid connectionId, CancellationToken ct) =>
        Ok(await Mediator.Send(new SetCmsConnectionEnabledRequest { WebsiteId = websiteId, ConnectionId = connectionId, Enabled = false }, ct).ConfigureAwait(false));

    /// <summary>Re-enables a disabled connection; it returns as Pending until it is tested. Owner/admin only.</summary>
    [HttpPost("connections/{connectionId:guid}/enable")]
    [Authorize(Policy = "OrgAdmin")]
    public async Task<IActionResult> EnableConnection(Guid websiteId, Guid connectionId, CancellationToken ct) =>
        Ok(await Mediator.Send(new SetCmsConnectionEnabledRequest { WebsiteId = websiteId, ConnectionId = connectionId, Enabled = true }, ct).ConfigureAwait(false));

    /// <summary>Disconnects the CMS connection; history and audit are kept. Owner/admin only.</summary>
    [HttpDelete("connections/{connectionId:guid}")]
    [Authorize(Policy = "OrgAdmin")]
    public async Task<IActionResult> Disconnect(Guid websiteId, Guid connectionId, CancellationToken ct) =>
        Ok(await Mediator.Send(new DisconnectCmsConnectionRequest { WebsiteId = websiteId, ConnectionId = connectionId }, ct).ConfigureAwait(false));

    // ---- recommendations, preview, validation ----

    /// <summary>Approved recommendations the connected CMS provider can apply.</summary>
    [HttpGet("recommendations")]
    public async Task<IActionResult> Recommendations(Guid websiteId, [FromQuery] Guid connectionId, CancellationToken ct) =>
        Ok(await Mediator.Send(new ListCmsEligibleRecommendationsRequest { WebsiteId = websiteId, ConnectionId = connectionId }, ct).ConfigureAwait(false));

    /// <summary>Generates the exact before/after preview by reading the live CMS value. Publishes nothing. Owner/admin only.</summary>
    [HttpPost("preview")]
    [Authorize(Policy = "OrgAdmin")]
    [EnableRateLimiting("expensive")]
    public async Task<IActionResult> Preview(Guid websiteId, [FromBody] CmsPreviewBody body, CancellationToken ct) =>
        Ok(await Mediator.Send(new GenerateCmsPreviewRequest { WebsiteId = websiteId, ConnectionId = body.ConnectionId, Items = body.Items ?? new() }, ct).ConfigureAwait(false));

    /// <summary>Retrieves a stored preview (the change with its before/after values, difference, conflict and validation status).</summary>
    [HttpGet("changes/{changeId:guid}/preview")]
    public async Task<IActionResult> ChangePreview(Guid websiteId, Guid changeId, CancellationToken ct) =>
        Ok(await Mediator.Send(new GetCmsChangeRequest { WebsiteId = websiteId, ChangeId = changeId }, ct).ConfigureAwait(false));

    /// <summary>Validates previewed changes (content rules, status, freshness) without calling the CMS. Owner/admin only.</summary>
    [HttpPost("changes/validate")]
    [Authorize(Policy = "OrgAdmin")]
    public async Task<IActionResult> Validate(Guid websiteId, [FromBody] CmsValidateBody body, CancellationToken ct) =>
        Ok(await Mediator.Send(new ValidateCmsChangesRequest { WebsiteId = websiteId, ChangeIds = body.ChangeIds ?? new() }, ct).ConfigureAwait(false));

    // ---- approval, publishing, results ----

    /// <summary>Grants explicit approval to the exact previewed changes. Approval alone never publishes. Owner/admin only.</summary>
    [HttpPost("changes/approve")]
    [Authorize(Policy = "OrgAdmin")]
    public async Task<IActionResult> Approve(Guid websiteId, [FromBody] CmsApproveBody body, CancellationToken ct) =>
        Ok(await Mediator.Send(new ApproveCmsChangesRequest { WebsiteId = websiteId, Items = body.Items ?? new(), Confirmed = body.Confirmed }, ct).ConfigureAwait(false));

    /// <summary>Queues approved changes for publishing. Honours the Idempotency-Key header: a repeat returns what was queued. Owner/admin only.</summary>
    [HttpPost("changes/apply")]
    [Authorize(Policy = "OrgAdmin")]
    public async Task<IActionResult> Apply(Guid websiteId, [FromBody] CmsApplyBody body, CancellationToken ct) =>
        Ok(await Mediator.Send(new ApplyCmsChangesRequest
        {
            WebsiteId = websiteId, ApprovalId = body.ApprovalId, ChangeIds = body.ChangeIds ?? new(),
            IdempotencyKey = Request.Headers.TryGetValue("Idempotency-Key", out var key) ? key.ToString() : null
        }, ct).ConfigureAwait(false));

    /// <summary>Paged list of change applications (optionally by status).</summary>
    [HttpGet("changes")]
    public async Task<IActionResult> Changes(Guid websiteId, [FromQuery] string? status, CancellationToken ct, [FromQuery] int pageNumber = 1, [FromQuery] int pageSize = 10) =>
        Ok(await Mediator.Send(new ListCmsChangesRequest { WebsiteId = websiteId, Status = status, PageNumber = pageNumber, PageSize = pageSize }, ct).ConfigureAwait(false));

    /// <summary>One change application with its status and results.</summary>
    [HttpGet("changes/{changeId:guid}")]
    public async Task<IActionResult> Change(Guid websiteId, Guid changeId, CancellationToken ct) =>
        Ok(await Mediator.Send(new GetCmsChangeRequest { WebsiteId = websiteId, ChangeId = changeId }, ct).ConfigureAwait(false));

    /// <summary>Publishing status and batch progress of one change.</summary>
    [HttpGet("changes/{changeId:guid}/status")]
    public async Task<IActionResult> ChangeStatus(Guid websiteId, Guid changeId, CancellationToken ct) =>
        Ok(await Mediator.Send(new GetCmsChangeStatusRequest { WebsiteId = websiteId, ChangeId = changeId }, ct).ConfigureAwait(false));

    /// <summary>Rolls an applied change back to its recorded before value when the CMS supports it and the live value is unchanged. Owner/admin only.</summary>
    [HttpPost("changes/{changeId:guid}/rollback")]
    [Authorize(Policy = "OrgAdmin")]
    public async Task<IActionResult> Rollback(Guid websiteId, Guid changeId, [FromBody] CmsRollbackBody body, CancellationToken ct) =>
        Ok(await Mediator.Send(new RollbackCmsChangeRequest { WebsiteId = websiteId, ChangeId = changeId, Confirmed = body.Confirmed }, ct).ConfigureAwait(false));

    /// <summary>The organization-scoped CMS audit history of the website (optionally one change or action).</summary>
    [HttpGet("audit-logs")]
    public async Task<IActionResult> AuditLogs(Guid websiteId, [FromQuery] Guid? changeId, [FromQuery] string? action, CancellationToken ct, [FromQuery] int pageNumber = 1, [FromQuery] int pageSize = 20) =>
        Ok(await Mediator.Send(new ListCmsAuditLogsRequest { WebsiteId = websiteId, ChangeId = changeId, Action = action, PageNumber = pageNumber, PageSize = pageSize }, ct).ConfigureAwait(false));
}

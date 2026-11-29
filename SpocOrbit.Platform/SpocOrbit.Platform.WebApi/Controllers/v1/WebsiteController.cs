using Asp.Versioning;
using SpocOrbit.Platform.Application.Commands.ArchiveWebsite;
using SpocOrbit.Platform.Application.Commands.IssueVerificationToken;
using SpocOrbit.Platform.Application.Commands.RevokeVerification;
using SpocOrbit.Platform.Application.Commands.VerifyWebsite;
using SpocOrbit.Platform.Application.Commands.CreateWebsite;
using SpocOrbit.Platform.Application.Commands.DeleteWebsite;
using SpocOrbit.Platform.Application.Commands.UpdateWebsite;
using SpocOrbit.Platform.Application.Queries.GetVerificationStatus;
using SpocOrbit.Platform.Application.Queries.GetWebsite;
using SpocOrbit.Platform.Application.Queries.ListWebsites;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;

namespace SpocOrbit.Platform.WebApi.Controllers.v1;

/// <summary>
/// Website management (DG-WEB-001). Thin controller: binds the request and dispatches via MediatR.
/// Every operation is tenant-scoped to the caller's active organization (enforced in the service),
/// and creation is gated by the plan's website entitlement.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/websites")]
[Authorize]
public sealed class WebsiteController : ControllerBase
{
    private ISender? _mediator;
    private ISender Mediator => _mediator ??= HttpContext.RequestServices.GetRequiredService<ISender>();

    [HttpGet]
    public async Task<IActionResult> List([FromQuery] bool includeArchived, CancellationToken ct) =>
        Ok(await Mediator.Send(new ListWebsitesRequest { IncludeArchived = includeArchived }, ct).ConfigureAwait(false));

    [HttpGet("{websiteId:guid}")]
    public async Task<IActionResult> Get(Guid websiteId, CancellationToken ct) =>
        Ok(await Mediator.Send(new GetWebsiteRequest { WebsiteId = websiteId }, ct).ConfigureAwait(false));

    [HttpPost]
    public async Task<IActionResult> Create([FromBody] CreateWebsiteRequest request, CancellationToken ct) =>
        Ok(await Mediator.Send(request, ct).ConfigureAwait(false));

    [HttpPut("{websiteId:guid}")]
    [HttpPatch("{websiteId:guid}")]
    public async Task<IActionResult> Update(Guid websiteId, [FromBody] UpdateWebsiteRequest request, CancellationToken ct)
    {
        request.WebsiteId = websiteId;
        return Ok(await Mediator.Send(request, ct).ConfigureAwait(false));
    }

    [HttpPost("{websiteId:guid}/archive")]
    public async Task<IActionResult> Archive(Guid websiteId, CancellationToken ct) =>
        Ok(await Mediator.Send(new ArchiveWebsiteRequest { WebsiteId = websiteId }, ct).ConfigureAwait(false));

    [HttpDelete("{websiteId:guid}")]
    public async Task<IActionResult> Delete(Guid websiteId, CancellationToken ct) =>
        Ok(await Mediator.Send(new DeleteWebsiteRequest { WebsiteId = websiteId }, ct).ConfigureAwait(false));

    // ---- Ownership verification (DG-WEB-002) ----

    /// <summary>Issues (or refreshes) a meta-tag verification token for the website.</summary>
    [HttpPost("{websiteId:guid}/verification/token")]
    public async Task<IActionResult> IssueVerificationToken(Guid websiteId, CancellationToken ct) =>
        Ok(await Mediator.Send(new IssueVerificationTokenRequest { WebsiteId = websiteId }, ct).ConfigureAwait(false));

    /// <summary>Current verification status for the website.</summary>
    [HttpGet("{websiteId:guid}/verification")]
    public async Task<IActionResult> VerificationStatus(Guid websiteId, CancellationToken ct) =>
        Ok(await Mediator.Send(new GetVerificationStatusRequest { WebsiteId = websiteId }, ct).ConfigureAwait(false));

    /// <summary>Runs verification: fetches the site and checks for the meta tag.</summary>
    [HttpPost("{websiteId:guid}/verify")]
    public async Task<IActionResult> Verify(Guid websiteId, CancellationToken ct) =>
        Ok(await Mediator.Send(new VerifyWebsiteRequest { WebsiteId = websiteId }, ct).ConfigureAwait(false));

    /// <summary>Revokes the active verification token.</summary>
    [HttpDelete("{websiteId:guid}/verification")]
    public async Task<IActionResult> RevokeVerification(Guid websiteId, CancellationToken ct) =>
        Ok(await Mediator.Send(new RevokeVerificationRequest { WebsiteId = websiteId }, ct).ConfigureAwait(false));
}

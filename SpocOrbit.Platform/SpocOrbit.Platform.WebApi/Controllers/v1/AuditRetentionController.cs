using Asp.Versioning;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using SpocOrbit.Platform.Application.Commands.UpdateAuditRetentionPolicy;
using SpocOrbit.Platform.Application.Queries.GetAuditCleanupStatus;
using SpocOrbit.Platform.Application.Queries.GetAuditRetentionPolicy;
using SpocOrbit.Platform.Application.Queries.ListAuditCleanupHistory;

namespace SpocOrbit.Platform.WebApi.Controllers.v1;

/// <summary>Body of the retention update; <c>websiteId</c> is optional (a website override instead of the organization policy).</summary>
public sealed record AuditRetentionBody(int SnapshotRetentionDays, int PageDataRetentionDays, int ComparisonRetentionDays, bool AutoCleanupEnabled);

/// <summary>
/// DG-ON-013 Flow 2: audit retention policy and cleanup monitoring. Everything here is administrative (OrgAdmin); the plan limit and the
/// minimums are enforced in the service, and every policy change is logged.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/audit-retention")]
[Authorize(Policy = "OrgAdmin")]
public sealed class AuditRetentionController : ControllerBase
{
    private ISender? _mediator;
    private ISender Mediator => _mediator ??= HttpContext.RequestServices.GetRequiredService<ISender>();

    [HttpGet]
    [HttpGet("~/api/v{version:apiVersion}/websites/{websiteId:guid}/audit-retention")]
    public async Task<IActionResult> Get(Guid? websiteId, CancellationToken ct) =>
        Ok(await Mediator.Send(new GetAuditRetentionPolicyRequest { WebsiteId = websiteId }, ct).ConfigureAwait(false));

    [HttpPut]
    [HttpPut("~/api/v{version:apiVersion}/websites/{websiteId:guid}/audit-retention")]
    public async Task<IActionResult> Update(Guid? websiteId, [FromBody] AuditRetentionBody body, CancellationToken ct) =>
        Ok(await Mediator.Send(new UpdateAuditRetentionPolicyRequest
        {
            WebsiteId = websiteId, SnapshotRetentionDays = body.SnapshotRetentionDays, PageDataRetentionDays = body.PageDataRetentionDays,
            ComparisonRetentionDays = body.ComparisonRetentionDays, AutoCleanupEnabled = body.AutoCleanupEnabled
        }, ct).ConfigureAwait(false));

    [HttpGet("cleanup-status")]
    [HttpGet("~/api/v{version:apiVersion}/websites/{websiteId:guid}/audit-retention/cleanup-status")]
    public async Task<IActionResult> CleanupStatus(Guid? websiteId, CancellationToken ct) =>
        Ok(await Mediator.Send(new GetAuditCleanupStatusRequest { WebsiteId = websiteId }, ct).ConfigureAwait(false));

    [HttpGet("cleanup-history")]
    [HttpGet("~/api/v{version:apiVersion}/websites/{websiteId:guid}/audit-retention/cleanup-history")]
    public async Task<IActionResult> CleanupHistory([FromQuery] int page, [FromQuery] int pageSize, CancellationToken ct) =>
        Ok(await Mediator.Send(new ListAuditCleanupHistoryRequest { Page = page <= 0 ? 1 : page, PageSize = pageSize <= 0 ? 25 : pageSize }, ct).ConfigureAwait(false));
}

using Asp.Versioning;
using SpocOrbit.Platform.Application.Commands.AddMember;
using SpocOrbit.Platform.Application.Commands.CreateOrganization;
using SpocOrbit.Platform.Application.Commands.RemoveMember;
using SpocOrbit.Platform.Application.Commands.SelectOrganization;
using SpocOrbit.Platform.Application.Commands.UpdateMemberRole;
using SpocOrbit.Platform.Application.Models.Auth;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Queries.GetCurrentOrganization;
using SpocOrbit.Platform.Application.Queries.ListMembers;
using SpocOrbit.Platform.Application.Queries.ListOrganizations;
using SpocOrbit.Platform.WebApi.Common;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;

namespace SpocOrbit.Platform.WebApi.Controllers.v1;

/// <summary>
/// Organization &amp; workspace endpoints (DG-AUTH-002). Thin controller: it binds the request,
/// applies auth policies, writes session cookies for create/select, and dispatches every
/// operation through MediatR (mirrors the reference architecture's controller → handler flow).
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/organizations")]
[Authorize]
public sealed class OrganizationController : ControllerBase
{
    private readonly AuthCookieWriter _cookies;

    public OrganizationController(AuthCookieWriter cookies) => _cookies = cookies;

    private ISender? _mediator;
    private ISender Mediator => _mediator ??= HttpContext.RequestServices.GetRequiredService<ISender>();

    private string? Ip => HttpContext.Connection.RemoteIpAddress?.ToString();

    // ---- Workspace list / current / create / select ----

    [HttpGet]
    public async Task<IActionResult> List(CancellationToken ct) =>
        Ok(await Mediator.Send(new ListOrganizationsRequest(), ct).ConfigureAwait(false));

    [HttpGet("current")]
    public async Task<IActionResult> Current(CancellationToken ct) =>
        Ok(await Mediator.Send(new GetCurrentOrganizationRequest(), ct).ConfigureAwait(false));

    [HttpPost]
    public async Task<IActionResult> Create([FromBody] CreateOrganizationRequest request, CancellationToken ct)
    {
        request.Ip = Ip;
        var result = await Mediator.Send(request, ct).ConfigureAwait(false);
        return WriteSession(result, "Organization created.");
    }

    [HttpPost("{organizationId:guid}/select")]
    public async Task<IActionResult> Select(Guid organizationId, CancellationToken ct)
    {
        var request = new SelectOrganizationRequest { OrganizationId = organizationId, Ip = Ip };
        var result = await Mediator.Send(request, ct).ConfigureAwait(false);
        return WriteSession(result, "Workspace switched.");
    }

    // ---- Membership ----

    [HttpGet("{organizationId:guid}/members")]
    [Authorize(Policy = "OrgMember")]
    public async Task<IActionResult> Members(Guid organizationId, CancellationToken ct) =>
        Ok(await Mediator.Send(new ListMembersRequest { OrganizationId = organizationId }, ct).ConfigureAwait(false));

    [HttpPost("{organizationId:guid}/members")]
    [Authorize(Policy = "OrgAdmin")]
    public async Task<IActionResult> AddMember(Guid organizationId, [FromBody] AddMemberRequest request, CancellationToken ct)
    {
        request.OrganizationId = organizationId;
        return Ok(await Mediator.Send(request, ct).ConfigureAwait(false));
    }

    [HttpPatch("{organizationId:guid}/members/{userId:guid}")]
    [Authorize(Policy = "OrgOwner")]
    public async Task<IActionResult> UpdateMemberRole(Guid organizationId, Guid userId, [FromBody] UpdateMemberRoleRequest request, CancellationToken ct)
    {
        request.OrganizationId = organizationId;
        request.UserId = userId;
        return Ok(await Mediator.Send(request, ct).ConfigureAwait(false));
    }

    [HttpDelete("{organizationId:guid}/members/{userId:guid}")]
    [Authorize(Policy = "OrgAdmin")]
    public async Task<IActionResult> RemoveMember(Guid organizationId, Guid userId, CancellationToken ct) =>
        Ok(await Mediator.Send(new RemoveMemberRequest { OrganizationId = organizationId, UserId = userId }, ct).ConfigureAwait(false));

    /// <summary>Writes the re-issued session cookies and returns only the profile in the body.</summary>
    private IActionResult WriteSession(ApiResponse<AuthResult> result, string message)
    {
        if (result.Payload is null)
        {
            return Ok(result);
        }
        _cookies.WriteTokens(Response, result.Payload.Tokens);
        return Ok(ApiResponse<UserProfile>.Ok(result.Payload.User, message));
    }
}

using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace SpocOrbit.Platform.WebApi.Controllers;

/// <summary>Base for authenticated, versioned controllers. Exposes MediatR to derived types.</summary>
[ApiController]
[Authorize]
[Route("api/v{version:apiVersion}/[controller]")]
public abstract class BaseApiController : ControllerBase
{
    private ISender? _mediator;
    protected ISender Mediator => _mediator ??= HttpContext.RequestServices.GetRequiredService<ISender>();
}

/// <summary>Base for endpoints that must be reachable without authentication.</summary>
[ApiController]
[AllowAnonymous]
public abstract class BaseAnonymousController : ControllerBase
{
    private ISender? _mediator;
    protected ISender Mediator => _mediator ??= HttpContext.RequestServices.GetRequiredService<ISender>();
}

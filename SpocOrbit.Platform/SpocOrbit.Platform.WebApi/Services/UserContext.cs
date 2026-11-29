using System.Security.Claims;
using SpocOrbit.Platform.Domain.Abstractions;
using SpocOrbit.Platform.Domain.Constants;

namespace SpocOrbit.Platform.WebApi.Services;

/// <summary>Resolves <see cref="ICurrentUser"/> from the authenticated principal on the request.</summary>
public sealed class UserContext : ICurrentUser
{
    private readonly IHttpContextAccessor _httpContextAccessor;

    public UserContext(IHttpContextAccessor httpContextAccessor)
        => _httpContextAccessor = httpContextAccessor;

    private ClaimsPrincipal? Principal => _httpContextAccessor.HttpContext?.User;

    public bool IsAuthenticated => Principal?.Identity?.IsAuthenticated ?? false;

    public Guid UserId =>
        Guid.TryParse(Principal?.FindFirst(ClaimTypes.NameIdentifier)?.Value, out var id) ? id : Guid.Empty;

    public Guid OrganizationId =>
        Guid.TryParse(Principal?.FindFirst(ClaimConstants.OrganizationId)?.Value, out var id) ? id : Guid.Empty;

    public string? Email => Principal?.FindFirst(ClaimTypes.Email)?.Value;

    public bool HasOrganization => OrganizationId != Guid.Empty;

    public IReadOnlyCollection<string> Roles =>
        Principal?.FindAll(ClaimTypes.Role).Select(c => c.Value).ToArray() ?? Array.Empty<string>();
}

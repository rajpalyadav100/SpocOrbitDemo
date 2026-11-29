using SpocOrbit.Platform.Domain.Entities.Identity;

namespace SpocOrbit.Platform.Application.Ports.Out;

/// <summary>Issues signed access tokens for authenticated users.</summary>
public interface IJwtTokenService
{
    AccessToken CreateAccessToken(User user, Guid organizationId, IEnumerable<string> roles);
}

/// <summary>An issued bearer token and its absolute expiry.</summary>
public sealed record AccessToken(string Token, DateTimeOffset ExpiresAtUtc);

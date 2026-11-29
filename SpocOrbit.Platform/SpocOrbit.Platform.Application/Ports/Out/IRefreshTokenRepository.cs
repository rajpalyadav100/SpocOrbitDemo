using SpocOrbit.Platform.Domain.Entities.Identity;

namespace SpocOrbit.Platform.Application.Ports.Out;

public interface IRefreshTokenRepository
{
    Task AddAsync(RefreshToken token, CancellationToken ct = default);
    Task<RefreshToken?> GetByHashAsync(string tokenHash, CancellationToken ct = default);
    Task RevokeAsync(Guid id, Guid? replacedBy, CancellationToken ct = default);
    Task RevokeAllForUserAsync(Guid userId, CancellationToken ct = default);
}

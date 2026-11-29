using SpocOrbit.Platform.Domain.Entities.Identity;
using SpocOrbit.Platform.Domain.Enum;

namespace SpocOrbit.Platform.Application.Ports.Out;

public interface IExternalLoginRepository
{
    Task<ExternalLogin?> GetAsync(AuthProvider provider, string providerKey, CancellationToken ct = default);
    Task AddAsync(ExternalLogin login, CancellationToken ct = default);
}

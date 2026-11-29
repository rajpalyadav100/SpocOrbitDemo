using SpocOrbit.Platform.Application.Ports.Out;
using SpocOrbit.Platform.Domain.Entities.Identity;
using SpocOrbit.Platform.Domain.Enum;
using SpocOrbit.Platform.Infrastructure.PersistentAdapters.SqlServer;

namespace SpocOrbit.Platform.Infrastructure.Repositories;

public sealed class ExternalLoginRepository : IExternalLoginRepository
{
    private readonly DapperDataAccess _db;
    public ExternalLoginRepository(DapperDataAccess db) => _db = db;

    public Task<ExternalLogin?> GetAsync(AuthProvider provider, string providerKey, CancellationToken ct = default) =>
        _db.QuerySingleOrDefaultAsync<ExternalLogin>(
            "SELECT id, user_id, provider, provider_key, created_at FROM external_logins WHERE provider = @provider AND provider_key = @providerKey",
            new { provider = (int)provider, providerKey }, ct);

    public Task AddAsync(ExternalLogin login, CancellationToken ct = default) =>
        _db.ExecuteAsync(
            "INSERT INTO external_logins (id, user_id, provider, provider_key) VALUES (@Id, @UserId, @Provider, @ProviderKey)",
            new { login.Id, login.UserId, Provider = (int)login.Provider, login.ProviderKey }, ct);
}

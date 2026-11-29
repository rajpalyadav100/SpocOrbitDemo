using Microsoft.Extensions.Configuration;
using SpocOrbit.Platform.Application.Cms;
using SpocOrbit.Platform.Application.Ports.Out;

namespace SpocOrbit.Platform.Infrastructure.ExternalServices.Cms;

/// <summary>
/// BE-ON-015: resolves CMS credentials from configuration (<c>Cms:Credentials:&lt;ref&gt;</c>). Values come from user-secrets or environment variables
/// (<c>Cms__Credentials__&lt;ref&gt;</c>); the Azure Key Vault configuration provider exposes secrets named <c>Cms--Credentials--&lt;ref&gt;</c> under the same
/// keys, so the documented target setup needs no code change. Nothing is ever written to appsettings, tables or logs.
/// </summary>
public sealed class ConfigurationSecretStore : ISecretStore
{
    private readonly IConfiguration _configuration;
    public ConfigurationSecretStore(IConfiguration configuration) => _configuration = configuration;

    public Task<string?> GetSecretAsync(string credentialRef, CancellationToken ct = default)
    {
        // The reference is a configuration key segment: only plain tokens are accepted so it cannot address any other setting.
        if (!CmsRules.IsValidCredentialRef(credentialRef)) return Task.FromResult<string?>(null);

        var value = _configuration[$"Cms:Credentials:{credentialRef}"];
        return Task.FromResult(string.IsNullOrWhiteSpace(value) ? null : value);
    }
}

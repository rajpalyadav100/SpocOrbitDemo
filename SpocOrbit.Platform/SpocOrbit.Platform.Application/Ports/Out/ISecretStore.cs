namespace SpocOrbit.Platform.Application.Ports.Out;

/// <summary>
/// BE-ON-015: resolves CMS credentials by opaque reference. Secrets never enter CMS tables, DTOs or logs: the database stores only the reference.
/// The shipped implementation reads configuration keys (<c>Cms:Credentials:&lt;ref&gt;</c>), so user-secrets, environment variables or the Azure Key Vault
/// configuration provider can supply the values.
/// </summary>
public interface ISecretStore
{
    /// <summary>The secret for the reference, or null when the reference is invalid or unknown. For WordPress: "user:application-password".</summary>
    Task<string?> GetSecretAsync(string credentialRef, CancellationToken ct = default);
}

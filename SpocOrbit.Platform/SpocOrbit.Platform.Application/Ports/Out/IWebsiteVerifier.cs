namespace SpocOrbit.Platform.Application.Ports.Out;

/// <summary>
/// Fetches a website and returns the ownership-verification token values it advertises
/// (e.g. the content of &lt;meta name="{metaName}"&gt; tags). Implementations MUST guard against
/// SSRF (HTTPS only, block private/loopback hosts, timeout and size limits).
/// </summary>
public interface IWebsiteVerifier
{
    Task<IReadOnlyList<string>> FindTokensAsync(string url, string metaName, CancellationToken ct = default);
}

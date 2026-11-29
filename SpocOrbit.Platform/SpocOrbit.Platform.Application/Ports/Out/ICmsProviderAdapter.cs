using SpocOrbit.Platform.Domain.Enum;

namespace SpocOrbit.Platform.Application.Ports.Out;

/// <summary>BE-ON-015: why a CMS call did not succeed. Adapters report this instead of throwing, so the host never sees provider exceptions.</summary>
public enum CmsErrorKind
{
    None,
    AuthenticationFailed,
    PermissionDenied,
    Unavailable,
    RateLimited,
    ResourceNotFound,
    UnsupportedField,
    Rejected,
    Timeout,
    InvalidResponse
}

/// <summary>What a provider can do. Unsupported fields and rollback are rejected before any CMS call and exposed to clients.</summary>
public sealed record CmsCapabilities(IReadOnlyList<CmsChangeType> Fields, bool SupportsRollback);

/// <summary>A resolved CMS endpoint. <see cref="Credential"/> is the secret value; it is only passed to the adapter and never stored, returned or logged.</summary>
public sealed record CmsEndpoint(string BaseUrl, string Credential);

public sealed record CmsOperationResult(bool Success, CmsErrorKind Error, string Summary)
{
    public static CmsOperationResult Ok(string summary) => new(true, CmsErrorKind.None, summary);
    public static CmsOperationResult Fail(CmsErrorKind kind, string summary) => new(false, kind, summary);
}

public sealed record CmsResourceResult(bool Success, CmsErrorKind Error, string Summary, string? ResourceId)
{
    public static CmsResourceResult Found(string id) => new(true, CmsErrorKind.None, "Resource found.", id);
    public static CmsResourceResult Fail(CmsErrorKind kind, string summary) => new(false, kind, summary, null);
}

public sealed record CmsFieldResult(bool Success, CmsErrorKind Error, string Summary, string? Value)
{
    public static CmsFieldResult Ok(string value, string summary) => new(true, CmsErrorKind.None, summary, value);
    public static CmsFieldResult Fail(CmsErrorKind kind, string summary) => new(false, kind, summary, null);
}

/// <summary>
/// BE-ON-015: provider adapter port (WordPress first). Implementations validate every CMS response, cap size and time, route calls through the SSRF guard
/// and return a short, secret-free <c>Summary</c> that is safe to store. They never throw for provider failures.
/// </summary>
public interface ICmsProviderAdapter
{
    CmsProvider Provider { get; }

    CmsCapabilities Capabilities { get; }

    /// <summary>Checks API availability, authentication, site identity and the permissions needed to read and edit content.</summary>
    Task<CmsOperationResult> TestConnectionAsync(CmsEndpoint endpoint, CancellationToken ct = default);

    /// <summary>Finds the CMS resource (page/post) that serves the public page URL.</summary>
    Task<CmsResourceResult> ResolveResourceAsync(CmsEndpoint endpoint, string pageUrl, CancellationToken ct = default);

    /// <summary>Reads the current live value of one field of a resource.</summary>
    Task<CmsFieldResult> ReadFieldAsync(CmsEndpoint endpoint, string resourceId, CmsChangeType field, CancellationToken ct = default);

    /// <summary>Writes one field and returns the value the CMS reports back, so the caller can confirm it before marking anything Applied.</summary>
    Task<CmsFieldResult> WriteFieldAsync(CmsEndpoint endpoint, string resourceId, CmsChangeType field, string value, CancellationToken ct = default);
}

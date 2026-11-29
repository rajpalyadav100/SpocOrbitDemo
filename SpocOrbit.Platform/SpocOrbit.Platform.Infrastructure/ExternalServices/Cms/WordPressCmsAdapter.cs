using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Logging;
using SpocOrbit.Platform.Application.Cms;
using SpocOrbit.Platform.Application.Configuration;
using SpocOrbit.Platform.Application.Ports.Out;
using SpocOrbit.Platform.Domain.Enum;
using SpocOrbit.Platform.Infrastructure.Common.Net;

namespace SpocOrbit.Platform.Infrastructure.ExternalServices.Cms;

/// <summary>
/// BE-ON-015: WordPress REST adapter (core <c>/wp-json/wp/v2</c>, application-password basic auth; the credential is "user:application-password").
/// Supports the page/post title and the Yoast meta description (<c>_yoast_wpseo_metadesc</c>, only when the site registers it for the REST API).
/// Every call goes through the SSRF-guarded HttpClient (https only, redirects off), is time- and size-capped, never throws for provider failures, and
/// returns a short summary that contains no credentials, headers or response bodies.
/// </summary>
public sealed class WordPressCmsAdapter : ICmsProviderAdapter
{
    private const int MaxValueLength = 2000;
    private const string MetaKey = "_yoast_wpseo_metadesc";
    private static readonly Regex ResourceIdPattern = new(@"^(pages|posts):\d{1,12}$", RegexOptions.Compiled);

    private readonly HttpClient _http;
    private readonly CmsOptions _options;
    private readonly ILogger<WordPressCmsAdapter> _logger;

    public WordPressCmsAdapter(HttpClient http, CmsOptions options, ILogger<WordPressCmsAdapter> logger)
    {
        _http = http;
        _options = options;
        _logger = logger;
    }

    public CmsProvider Provider => CmsProvider.WordPress;

    public CmsCapabilities Capabilities { get; } = new(new[] { CmsChangeType.PageTitle, CmsChangeType.MetaDescription }, true);

    private sealed record Call(bool Ok, CmsErrorKind Error, string Summary, string? Body)
    {
        public static Call Fail(CmsErrorKind kind, string summary) => new(false, kind, summary, null);
    }

    public async Task<CmsOperationResult> TestConnectionAsync(CmsEndpoint endpoint, CancellationToken ct = default)
    {
        var root = await SendAsync(HttpMethod.Get, endpoint, "/wp-json/?_fields=name,home,url", null, ct);
        if (!root.Ok) return CmsOperationResult.Fail(root.Error, root.Summary);

        string? name;
        try
        {
            using var doc = JsonDocument.Parse(root.Body!);
            var home = ReadString(doc.RootElement, "home") ?? ReadString(doc.RootElement, "url");
            name = ReadString(doc.RootElement, "name");
            if (home is null) return CmsOperationResult.Fail(CmsErrorKind.InvalidResponse, "The address did not answer like a WordPress REST API.");
            if (!CmsRules.SameHost(home, endpoint.BaseUrl)) return CmsOperationResult.Fail(CmsErrorKind.Rejected, "The WordPress site identity does not match the connection address.");
        }
        catch (JsonException)
        {
            return CmsOperationResult.Fail(CmsErrorKind.InvalidResponse, "The address did not answer like a WordPress REST API.");
        }

        var me = await SendAsync(HttpMethod.Get, endpoint, "/wp-json/wp/v2/users/me?context=edit&_fields=id,capabilities", null, ct);
        if (!me.Ok) return CmsOperationResult.Fail(me.Error, me.Summary);

        try
        {
            using var doc = JsonDocument.Parse(me.Body!);
            var canEdit = doc.RootElement.TryGetProperty("capabilities", out var caps) && caps.ValueKind == JsonValueKind.Object
                && caps.TryGetProperty("edit_pages", out var editPages) && editPages.ValueKind == JsonValueKind.True;
            if (!canEdit) return CmsOperationResult.Fail(CmsErrorKind.PermissionDenied, "The CMS user is not allowed to edit pages.");
        }
        catch (JsonException)
        {
            return CmsOperationResult.Fail(CmsErrorKind.InvalidResponse, "The CMS returned an unreadable user response.");
        }

        return CmsOperationResult.Ok($"Connected to {Clip(name, 100) ?? "the WordPress site"}; the user can edit pages.");
    }

    public async Task<CmsResourceResult> ResolveResourceAsync(CmsEndpoint endpoint, string pageUrl, CancellationToken ct = default)
    {
        if (!Uri.TryCreate(pageUrl, UriKind.Absolute, out var page)) return CmsResourceResult.Fail(CmsErrorKind.ResourceNotFound, "The page URL is invalid.");
        var path = page.AbsolutePath.Trim('/');
        var slug = path.Split('/', StringSplitOptions.RemoveEmptyEntries).LastOrDefault();
        if (string.IsNullOrEmpty(slug)) return CmsResourceResult.Fail(CmsErrorKind.ResourceNotFound, "The home page cannot be matched by slug; provide the CMS resource id.");

        foreach (var kind in new[] { "pages", "posts" })
        {
            var call = await SendAsync(HttpMethod.Get, endpoint, $"/wp-json/wp/v2/{kind}?slug={Uri.EscapeDataString(slug)}&context=edit&_fields=id,link&per_page=5", null, ct);
            if (!call.Ok) return CmsResourceResult.Fail(call.Error, call.Summary);

            try
            {
                using var doc = JsonDocument.Parse(call.Body!);
                if (doc.RootElement.ValueKind != JsonValueKind.Array) return CmsResourceResult.Fail(CmsErrorKind.InvalidResponse, "The CMS returned an unexpected lookup response.");

                var matches = doc.RootElement.EnumerateArray()
                    .Where(e => e.TryGetProperty("link", out var link) && link.ValueKind == JsonValueKind.String && Uri.TryCreate(link.GetString(), UriKind.Absolute, out var u)
                                && string.Equals(u.AbsolutePath.Trim('/'), path, StringComparison.OrdinalIgnoreCase))
                    .Where(e => e.TryGetProperty("id", out var id) && id.ValueKind == JsonValueKind.Number)
                    .Select(e => e.GetProperty("id").GetInt64())
                    .ToList();

                if (matches.Count > 1) return CmsResourceResult.Fail(CmsErrorKind.Rejected, "More than one CMS item matches this page; provide the CMS resource id.");
                if (matches.Count == 1) return CmsResourceResult.Found($"{kind}:{matches[0]}");
            }
            catch (JsonException)
            {
                return CmsResourceResult.Fail(CmsErrorKind.InvalidResponse, "The CMS returned an unreadable lookup response.");
            }
        }

        return CmsResourceResult.Fail(CmsErrorKind.ResourceNotFound, "No CMS page or post matches this URL.");
    }

    public async Task<CmsFieldResult> ReadFieldAsync(CmsEndpoint endpoint, string resourceId, CmsChangeType field, CancellationToken ct = default)
    {
        if (!ResourceIdPattern.IsMatch(resourceId ?? string.Empty)) return CmsFieldResult.Fail(CmsErrorKind.Rejected, "The CMS resource id is invalid.");
        var call = await SendAsync(HttpMethod.Get, endpoint, ItemPath(resourceId!), null, ct);
        if (!call.Ok) return CmsFieldResult.Fail(call.Error, call.Summary);
        return ParseField(call.Body!, field, call.Summary);
    }

    public async Task<CmsFieldResult> WriteFieldAsync(CmsEndpoint endpoint, string resourceId, CmsChangeType field, string value, CancellationToken ct = default)
    {
        if (!ResourceIdPattern.IsMatch(resourceId ?? string.Empty)) return CmsFieldResult.Fail(CmsErrorKind.Rejected, "The CMS resource id is invalid.");

        string body = field switch
        {
            CmsChangeType.PageTitle => JsonSerializer.Serialize(new { title = value }),
            CmsChangeType.MetaDescription => JsonSerializer.Serialize(new { meta = new Dictionary<string, string> { [MetaKey] = value } }),
            _ => string.Empty
        };
        if (body.Length == 0) return CmsFieldResult.Fail(CmsErrorKind.UnsupportedField, "The CMS field is not supported.");

        var call = await SendAsync(HttpMethod.Post, endpoint, ItemPath(resourceId!), body, ct);
        if (!call.Ok) return CmsFieldResult.Fail(call.Error, call.Summary);

        var parsed = ParseField(call.Body!, field, call.Summary + " - Updated");
        return parsed;
    }

    private static string ItemPath(string resourceId)
    {
        var parts = resourceId.Split(':');
        return $"/wp-json/wp/v2/{parts[0]}/{parts[1]}?context=edit&_fields=title,meta";
    }

    private static CmsFieldResult ParseField(string body, CmsChangeType field, string summary)
    {
        try
        {
            using var doc = JsonDocument.Parse(body);
            var root = doc.RootElement;
            string? value = null;

            if (field == CmsChangeType.PageTitle)
            {
                if (root.TryGetProperty("title", out var title) && title.ValueKind == JsonValueKind.Object) value = ReadString(title, "raw");
                if (value is null) return CmsFieldResult.Fail(CmsErrorKind.InvalidResponse, "The CMS response did not contain the title.");
            }
            else
            {
                if (!root.TryGetProperty("meta", out var meta) || meta.ValueKind != JsonValueKind.Object || !meta.TryGetProperty(MetaKey, out var desc) || desc.ValueKind != JsonValueKind.String)
                {
                    return CmsFieldResult.Fail(CmsErrorKind.UnsupportedField, "The meta description is not exposed by the CMS. The SEO plugin field must be registered for the REST API.");
                }
                value = desc.GetString() ?? string.Empty;
            }

            if (value.Length > MaxValueLength) return CmsFieldResult.Fail(CmsErrorKind.InvalidResponse, "The current CMS value is too long to preview safely.");
            return CmsFieldResult.Ok(value, summary);
        }
        catch (JsonException)
        {
            return CmsFieldResult.Fail(CmsErrorKind.InvalidResponse, "The CMS returned an unreadable response.");
        }
    }

    private async Task<Call> SendAsync(HttpMethod method, CmsEndpoint endpoint, string path, string? jsonBody, CancellationToken ct)
    {
        if (!Uri.TryCreate(endpoint.BaseUrl.TrimEnd('/') + path, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps)
        {
            return Call.Fail(CmsErrorKind.Rejected, "The CMS address must be an https URL.");
        }
        if (endpoint.Credential.IndexOf(':') <= 0) return Call.Fail(CmsErrorKind.AuthenticationFailed, "The CMS credential has an unsupported format.");

        using var request = new HttpRequestMessage(method, uri);
        request.Headers.Authorization = new AuthenticationHeaderValue("Basic", Convert.ToBase64String(Encoding.UTF8.GetBytes(endpoint.Credential)));
        request.Headers.Accept.ParseAdd("application/json");
        if (jsonBody is not null) request.Content = new StringContent(jsonBody, Encoding.UTF8, "application/json");

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(TimeSpan.FromSeconds(Math.Max(1, _options.TimeoutSeconds)));

        try
        {
            using var response = await _http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, timeout.Token).ConfigureAwait(false);
            var code = (int)response.StatusCode;

            if (code is >= 200 and < 300)
            {
                var body = await ReadCappedAsync(response, timeout.Token).ConfigureAwait(false);
                return body is null
                    ? Call.Fail(CmsErrorKind.InvalidResponse, "The CMS response was too large.")
                    : new Call(true, CmsErrorKind.None, $"{code} {response.ReasonPhrase}".Trim(), body);
            }

            return response.StatusCode switch
            {
                HttpStatusCode.Unauthorized => Call.Fail(CmsErrorKind.AuthenticationFailed, "The CMS rejected the credentials (401)."),
                HttpStatusCode.Forbidden => Call.Fail(CmsErrorKind.PermissionDenied, "The CMS user does not have the required permission (403)."),
                HttpStatusCode.NotFound => Call.Fail(CmsErrorKind.ResourceNotFound, "The CMS resource or API route was not found (404)."),
                HttpStatusCode.TooManyRequests => Call.Fail(CmsErrorKind.RateLimited, "The CMS rate limit was reached (429)."),
                HttpStatusCode.BadRequest or HttpStatusCode.UnprocessableEntity => Call.Fail(CmsErrorKind.Rejected, $"The CMS rejected the request ({code})."),
                >= HttpStatusCode.InternalServerError => Call.Fail(CmsErrorKind.Unavailable, $"The CMS is unavailable ({code})."),
                _ when code is >= 300 and < 400 => Call.Fail(CmsErrorKind.Rejected, "The CMS answered with a redirect, which is not followed."),
                _ => Call.Fail(CmsErrorKind.InvalidResponse, $"The CMS answered with an unexpected status ({code}).")
            };
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            return Call.Fail(CmsErrorKind.Timeout, "The CMS did not answer in time.");
        }
        catch (HttpRequestException ex) when (SsrfGuard.IsBlocked(ex))
        {
            return Call.Fail(CmsErrorKind.Rejected, "The CMS address is not allowed.");
        }
        catch (HttpRequestException ex)
        {
            _logger.LogWarning("CMS request failed: {Reason}", ex.GetType().Name);
            return Call.Fail(CmsErrorKind.Unavailable, "The CMS could not be reached.");
        }
    }

    private async Task<string?> ReadCappedAsync(HttpResponseMessage response, CancellationToken ct)
    {
        var limit = Math.Max(1024, _options.MaxResponseBytes);
        if (response.Content.Headers.ContentLength is { } length && length > limit) return null;

        await using var stream = await response.Content.ReadAsStreamAsync(ct).ConfigureAwait(false);
        using var buffer = new MemoryStream();
        var chunk = new byte[8192];
        int read;
        while ((read = await stream.ReadAsync(chunk, ct).ConfigureAwait(false)) > 0)
        {
            if (buffer.Length + read > limit) return null;
            buffer.Write(chunk, 0, read);
        }
        return Encoding.UTF8.GetString(buffer.ToArray());
    }

    private static string? ReadString(JsonElement element, string name) =>
        element.ValueKind == JsonValueKind.Object && element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;

    private static string? Clip(string? value, int max) => value is null || value.Length <= max ? value : value[..max];
}

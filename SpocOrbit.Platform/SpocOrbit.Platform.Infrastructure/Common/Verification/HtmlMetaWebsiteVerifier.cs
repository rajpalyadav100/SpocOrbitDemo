using System.Net;
using System.Net.Sockets;
using System.Text.RegularExpressions;
using SpocOrbit.Platform.Application.Ports.Out;
using Microsoft.Extensions.Logging;

namespace SpocOrbit.Platform.Infrastructure.Common.Verification;

/// <summary>
/// Fetches a website over HTTPS and extracts the content of &lt;meta name="{metaName}"&gt; tags.
/// SSRF-hardened: HTTPS only, blocks private/loopback/link-local hosts, short timeout, capped body.
/// </summary>
public sealed partial class HtmlMetaWebsiteVerifier : IWebsiteVerifier
{
    private const int MaxBytes = 512 * 1024;          // don't read more than 512 KB
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(5);

    private readonly HttpClient _http;
    private readonly ILogger<HtmlMetaWebsiteVerifier> _logger;

    public HtmlMetaWebsiteVerifier(HttpClient http, ILogger<HtmlMetaWebsiteVerifier> logger)
    {
        _http = http;
        _logger = logger;
    }

    public async Task<IReadOnlyList<string>> FindTokensAsync(string url, string metaName, CancellationToken ct = default)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps)
        {
            throw new InvalidOperationException("Only absolute HTTPS URLs can be verified.");
        }

        await GuardAgainstPrivateHostAsync(uri.Host, ct);

        using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        cts.CancelAfter(Timeout);

        using var response = await _http.GetAsync(uri, HttpCompletionOption.ResponseHeadersRead, cts.Token);
        response.EnsureSuccessStatusCode();

        var html = await ReadCappedAsync(response, cts.Token);
        return ExtractMetaContents(html, metaName);
    }

    private static async Task<string> ReadCappedAsync(HttpResponseMessage response, CancellationToken ct)
    {
        await using var stream = await response.Content.ReadAsStreamAsync(ct);
        var buffer = new byte[MaxBytes];
        var total = 0;
        int read;
        while (total < MaxBytes && (read = await stream.ReadAsync(buffer.AsMemory(total, MaxBytes - total), ct)) > 0)
        {
            total += read;
        }
        return System.Text.Encoding.UTF8.GetString(buffer, 0, total);
    }

    /// <summary>Returns the content attribute of every matching meta tag (name/content in any order).</summary>
    public static IReadOnlyList<string> ExtractMetaContents(string html, string metaName)
    {
        var results = new List<string>();
        foreach (Match m in MetaTagRegex().Matches(html))
        {
            var tag = m.Value;
            var name = NameAttrRegex().Match(tag);
            if (!name.Success || !string.Equals(name.Groups[1].Value, metaName, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }
            var content = ContentAttrRegex().Match(tag);
            if (content.Success)
            {
                results.Add(content.Groups[1].Value.Trim());
            }
        }
        return results;
    }

    private async Task GuardAgainstPrivateHostAsync(string host, CancellationToken ct)
    {
        IPAddress[] addresses;
        try
        {
            addresses = IPAddress.TryParse(host, out var literal)
                ? new[] { literal }
                : await Dns.GetHostAddressesAsync(host, ct);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "DNS resolution failed for verification host {Host}", host);
            throw new InvalidOperationException("Could not resolve the website host.");
        }

        if (addresses.Length == 0 || addresses.Any(IsPrivate))
        {
            throw new InvalidOperationException("Refusing to fetch a private or unroutable address.");
        }
    }

    private static bool IsPrivate(IPAddress ip)
    {
        if (IPAddress.IsLoopback(ip))
        {
            return true;
        }
        var bytes = ip.GetAddressBytes();
        if (ip.AddressFamily == AddressFamily.InterNetwork)
        {
            return bytes[0] == 10                                    // 10.0.0.0/8
                || (bytes[0] == 172 && bytes[1] >= 16 && bytes[1] <= 31) // 172.16.0.0/12
                || (bytes[0] == 192 && bytes[1] == 168)             // 192.168.0.0/16
                || (bytes[0] == 169 && bytes[1] == 254)             // link-local
                || bytes[0] == 0;                                   // 0.0.0.0/8
        }
        return ip.IsIPv6LinkLocal || ip.IsIPv6SiteLocal || ip.Equals(IPAddress.IPv6Loopback);
    }

    [GeneratedRegex("<meta\\b[^>]*>", RegexOptions.IgnoreCase)]
    private static partial Regex MetaTagRegex();

    [GeneratedRegex("name\\s*=\\s*[\"']([^\"']+)[\"']", RegexOptions.IgnoreCase)]
    private static partial Regex NameAttrRegex();

    [GeneratedRegex("content\\s*=\\s*[\"']([^\"']*)[\"']", RegexOptions.IgnoreCase)]
    private static partial Regex ContentAttrRegex();
}

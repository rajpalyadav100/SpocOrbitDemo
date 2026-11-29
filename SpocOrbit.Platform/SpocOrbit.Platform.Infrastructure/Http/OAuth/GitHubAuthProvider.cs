using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using SpocOrbit.Platform.Application.Models.Auth;
using SpocOrbit.Platform.Application.Ports.Out;
using SpocOrbit.Platform.Domain.Enum;
using SpocOrbit.Platform.Domain.Exceptions;
using SpocOrbit.Platform.Infrastructure.Common.Configuration;
using Microsoft.Extensions.Options;

namespace SpocOrbit.Platform.Infrastructure.Http.OAuth;

public sealed class GitHubAuthProvider : IExternalAuthProvider
{
    private const string AuthUrl = "https://github.com/login/oauth/authorize";
    private const string TokenUrl = "https://github.com/login/oauth/access_token";
    private const string UserUrl = "https://api.github.com/user";
    private const string EmailsUrl = "https://api.github.com/user/emails";

    private readonly IHttpClientFactory _http;
    private readonly ProviderCredentials _creds;

    public GitHubAuthProvider(IHttpClientFactory http, IOptions<OAuthOptions> options)
    {
        _http = http;
        _creds = options.Value.GitHub;
    }

    public AuthProvider Provider => AuthProvider.GitHub;
    public bool IsConfigured => !string.IsNullOrWhiteSpace(_creds.ClientId) && !string.IsNullOrWhiteSpace(_creds.ClientSecret);

    public string BuildAuthorizationUrl(string state, string redirectUri)
    {
        var q = new Dictionary<string, string?>
        {
            ["client_id"] = _creds.ClientId,
            ["redirect_uri"] = redirectUri,
            ["scope"] = "read:user user:email",
            ["state"] = state
        };
        return AuthUrl + "?" + string.Join("&", q.Select(kv => $"{kv.Key}={Uri.EscapeDataString(kv.Value ?? string.Empty)}"));
    }

    public async Task<ExternalUserInfo> ExchangeCodeAsync(string code, string redirectUri, CancellationToken ct = default)
    {
        var client = _http.CreateClient(nameof(GitHubAuthProvider));
        client.DefaultRequestHeaders.UserAgent.ParseAdd("SpocOrbitPlatform");

        using var tokenReq = new HttpRequestMessage(HttpMethod.Post, TokenUrl)
        {
            Content = new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["client_id"] = _creds.ClientId,
                ["client_secret"] = _creds.ClientSecret,
                ["code"] = code,
                ["redirect_uri"] = redirectUri
            })
        };
        tokenReq.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        using var tokenResp = await client.SendAsync(tokenReq, ct);
        tokenResp.EnsureSuccessStatusCode();
        var token = await tokenResp.Content.ReadFromJsonAsync<JsonElement>(cancellationToken: ct);
        var accessToken = token.GetProperty("access_token").GetString();

        using var userReq = new HttpRequestMessage(HttpMethod.Get, UserUrl);
        userReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        using var userResp = await client.SendAsync(userReq, ct);
        userResp.EnsureSuccessStatusCode();
        var user = await userResp.Content.ReadFromJsonAsync<JsonElement>(cancellationToken: ct);

        var id = user.GetProperty("id").GetRawText();
        var name = user.TryGetProperty("name", out var n) ? n.GetString() : null;
        var email = user.TryGetProperty("email", out var e) ? e.GetString() : null;

        // GitHub often hides the email on the profile; fetch the primary verified one.
        if (string.IsNullOrWhiteSpace(email))
        {
            using var emailReq = new HttpRequestMessage(HttpMethod.Get, EmailsUrl);
            emailReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
            using var emailResp = await client.SendAsync(emailReq, ct);
            if (emailResp.IsSuccessStatusCode)
            {
                var emails = await emailResp.Content.ReadFromJsonAsync<JsonElement>(cancellationToken: ct);
                foreach (var item in emails.EnumerateArray())
                {
                    if (item.TryGetProperty("primary", out var p) && p.GetBoolean())
                    {
                        email = item.GetProperty("email").GetString();
                        break;
                    }
                }
            }
        }

        if (string.IsNullOrWhiteSpace(email)) throw new UnauthorizedException("GitHub account has no accessible email.");
        return new ExternalUserInfo(AuthProvider.GitHub, id, email!, name);
    }
}

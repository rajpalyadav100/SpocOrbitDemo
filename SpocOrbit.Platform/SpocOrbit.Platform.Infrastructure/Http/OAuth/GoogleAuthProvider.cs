using System.Net.Http.Json;
using System.Text.Json;
using SpocOrbit.Platform.Application.Models.Auth;
using SpocOrbit.Platform.Application.Ports.Out;
using SpocOrbit.Platform.Domain.Enum;
using SpocOrbit.Platform.Domain.Exceptions;
using SpocOrbit.Platform.Infrastructure.Common.Configuration;
using Microsoft.Extensions.Options;

namespace SpocOrbit.Platform.Infrastructure.Http.OAuth;

public sealed class GoogleAuthProvider : IExternalAuthProvider
{
    private const string AuthUrl = "https://accounts.google.com/o/oauth2/v2/auth";
    private const string TokenUrl = "https://oauth2.googleapis.com/token";
    private const string UserInfoUrl = "https://www.googleapis.com/oauth2/v3/userinfo";

    private readonly IHttpClientFactory _http;
    private readonly ProviderCredentials _creds;

    public GoogleAuthProvider(IHttpClientFactory http, IOptions<OAuthOptions> options)
    {
        _http = http;
        _creds = options.Value.Google;
    }

    public AuthProvider Provider => AuthProvider.Google;
    public bool IsConfigured => !string.IsNullOrWhiteSpace(_creds.ClientId) && !string.IsNullOrWhiteSpace(_creds.ClientSecret);

    public string BuildAuthorizationUrl(string state, string redirectUri)
    {
        var q = new Dictionary<string, string?>
        {
            ["client_id"] = _creds.ClientId,
            ["redirect_uri"] = redirectUri,
            ["response_type"] = "code",
            ["scope"] = "openid email profile",
            ["state"] = state,
            ["access_type"] = "online",
            ["prompt"] = "select_account"
        };
        return AuthUrl + "?" + string.Join("&", q.Select(kv => $"{kv.Key}={Uri.EscapeDataString(kv.Value ?? string.Empty)}"));
    }

    public async Task<ExternalUserInfo> ExchangeCodeAsync(string code, string redirectUri, CancellationToken ct = default)
    {
        var client = _http.CreateClient(nameof(GoogleAuthProvider));
        using var tokenResp = await client.PostAsync(TokenUrl, new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["code"] = code,
            ["client_id"] = _creds.ClientId,
            ["client_secret"] = _creds.ClientSecret,
            ["redirect_uri"] = redirectUri,
            ["grant_type"] = "authorization_code"
        }), ct);
        tokenResp.EnsureSuccessStatusCode();
        var token = await tokenResp.Content.ReadFromJsonAsync<JsonElement>(cancellationToken: ct);
        var accessToken = token.GetProperty("access_token").GetString();

        using var req = new HttpRequestMessage(HttpMethod.Get, UserInfoUrl);
        req.Headers.Authorization = new("Bearer", accessToken);
        using var userResp = await client.SendAsync(req, ct);
        userResp.EnsureSuccessStatusCode();
        var user = await userResp.Content.ReadFromJsonAsync<JsonElement>(cancellationToken: ct);

        var sub = user.GetProperty("sub").GetString() ?? throw new UnauthorizedException("Google did not return an id.");
        var email = user.TryGetProperty("email", out var e) ? e.GetString() : null;
        var name = user.TryGetProperty("name", out var n) ? n.GetString() : null;
        if (string.IsNullOrWhiteSpace(email)) throw new UnauthorizedException("Google account has no email.");

        return new ExternalUserInfo(AuthProvider.Google, sub, email!, name);
    }
}

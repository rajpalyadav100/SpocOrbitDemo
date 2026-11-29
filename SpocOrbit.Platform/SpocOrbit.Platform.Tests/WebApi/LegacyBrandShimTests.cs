using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using FluentAssertions;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using SpocOrbit.Platform.Application.Models.Auth;
using SpocOrbit.Platform.Infrastructure.Compatibility;
using SpocOrbit.Platform.WebApi.Common;
using SpocOrbit.Platform.WebApi.Extensions;
using Xunit;

namespace SpocOrbit.Platform.Tests.WebApi;

/// <summary>BE-REN-001: the one-release compatibility shims (old cookie, old JWT issuer/audience, crawler
/// user agent) that keep sessions and customer allow-lists working after the Dev Growth -> SpocOrbit rename.</summary>
public class LegacyBrandShimTests
{
    private const string SigningKey = "unit-test-signing-key-at-least-32-characters-long";

    [Fact]
    public void Cookie_writer_reads_the_old_cookie_when_the_new_one_is_missing()
    {
        var writer = new AuthCookieWriter(Options.Create(new AuthCookieOptions()));
        var ctx = new DefaultHttpContext();
        ctx.Request.Headers.Cookie = $"{LegacyBrand.OldRefreshCookieName}=old-refresh; {LegacyBrand.OldAccessCookieName}=old-access";

        writer.ReadRefresh(ctx.Request).Should().Be("old-refresh");
        writer.ReadAccess(ctx.Request).Should().Be("old-access");
    }

    [Fact]
    public void Cookie_writer_prefers_the_new_cookie_when_both_exist()
    {
        var writer = new AuthCookieWriter(Options.Create(new AuthCookieOptions()));
        var ctx = new DefaultHttpContext();
        ctx.Request.Headers.Cookie = $"so_refresh=new-refresh; {LegacyBrand.OldRefreshCookieName}=old-refresh";

        writer.ReadRefresh(ctx.Request).Should().Be("new-refresh");
    }

    [Fact]
    public void Writing_tokens_reissues_under_new_names_and_expires_the_old_cookies()
    {
        var writer = new AuthCookieWriter(Options.Create(new AuthCookieOptions()));
        var ctx = new DefaultHttpContext();
        var now = DateTimeOffset.UtcNow;

        writer.WriteTokens(ctx.Response, new TokenPair("a", now.AddMinutes(15), "r", now.AddDays(14)));

        var setCookies = ctx.Response.Headers.SetCookie.ToString();
        setCookies.Should().Contain("so_access=a").And.Contain("so_refresh=r");
        setCookies.Should().Contain($"{LegacyBrand.OldAccessCookieName}=;").And.Contain($"{LegacyBrand.OldRefreshCookieName}=;");
    }

    [Theory]
    [InlineData(LegacyBrand.OldIssuer, LegacyBrand.OldAudience)]
    [InlineData("spocorbit.spocdev", "spocorbit.clients")]
    public void Jwt_validation_accepts_old_and_new_issuer_and_audience(string issuer, string audience)
    {
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Jwt:Issuer"] = "spocorbit.spocdev",
            ["Jwt:Audience"] = "spocorbit.clients",
            ["Jwt:SigningKey"] = SigningKey
        }).Build();
        var services = new ServiceCollection().AddLogging();
        services.AddJwtAuthentication(config);
        using var provider = services.BuildServiceProvider();
        var parameters = provider.GetRequiredService<IOptionsMonitor<JwtBearerOptions>>()
            .Get(JwtBearerDefaults.AuthenticationScheme).TokenValidationParameters;

        var token = new JwtSecurityTokenHandler().WriteToken(new JwtSecurityToken(
            issuer, audience, new[] { new Claim(ClaimTypes.NameIdentifier, "u1") },
            expires: DateTime.UtcNow.AddMinutes(5),
            signingCredentials: new SigningCredentials(
                new SymmetricSecurityKey(Encoding.UTF8.GetBytes(SigningKey)), SecurityAlgorithms.HmacSha256)));

        var act = () => new JwtSecurityTokenHandler().ValidateToken(token, parameters, out _);

        act.Should().NotThrow();
    }

    [Fact]
    public void Crawler_user_agent_carries_both_the_new_and_the_old_token()
    {
        LegacyBrand.CrawlerUserAgent.Should().Contain("SpocOrbitBot").And.Contain(LegacyBrand.OldUserAgentToken);
    }
}

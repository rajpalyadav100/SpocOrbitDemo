using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using FluentAssertions;
using Microsoft.IdentityModel.Tokens;
using SpocOrbit.Platform.Domain.Constants;
using SpocOrbit.Platform.Tests.Infrastructure;
using Xunit;

namespace SpocOrbit.Platform.Tests.WebApi;

/// <summary>
/// GAP-03 over HTTP: a signed-in caller without an organization role ("viewer") gets 403 on every crawl and audit-schedule write route, while reads
/// still work and a Member can still write.
/// </summary>
[Collection(LiveSqlServerCollection.Name)]
public sealed class CrawlWriteAuthorizationLiveTests : IDisposable
{
    private readonly LiveSqlServerFixture _db;
    private readonly Lazy<LiveApiFactory> _factory;

    public CrawlWriteAuthorizationLiveTests(LiveSqlServerFixture db)
    {
        _db = db;
        _factory = new Lazy<LiveApiFactory>(() => new LiveApiFactory(db.ConnectionString)); // not booted when the tests are skipped
    }

    public void Dispose()
    {
        if (_factory.IsValueCreated) _factory.Value.Dispose();
    }

    private HttpClient Client(Guid org, string role)
    {
        var claims = new[]
        {
            new Claim(ClaimTypes.NameIdentifier, Guid.NewGuid().ToString()), new Claim(ClaimConstants.OrganizationId, org.ToString()), new Claim(ClaimTypes.Role, role)
        };
        var jwt = new JwtSecurityToken("spocorbit.spocdev", "spocorbit.clients", claims, DateTime.UtcNow.AddMinutes(-1), DateTime.UtcNow.AddHours(1),
            new SigningCredentials(new SymmetricSecurityKey(Encoding.UTF8.GetBytes(LiveApiFactory.SigningKey)), SecurityAlgorithms.HmacSha256));
        var client = _factory.Value.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", new JwtSecurityTokenHandler().WriteToken(jwt));
        return client;
    }

    private static HttpRequestMessage Send(HttpMethod method, string url, object? body = null) =>
        new(method, url) { Content = body is null ? null : JsonContent.Create(body) };

    [SqlServerFact]
    public async Task EveryCrawlWriteRoute_ReturnsForbidden_ForAViewer()
    {
        var t = await _db.SeedTenantAsync();
        var viewer = Client(t.OrganizationId, "Viewer");
        var crawl = $"/api/v1/websites/{t.WebsiteId}/crawl";
        var schedules = $"/api/v1/websites/{t.WebsiteId}/audit-schedules";
        var id = Guid.NewGuid();
        var scheduleBody = new { frequency = "Weekly" };

        var writes = new[]
        {
            Send(HttpMethod.Put, $"{crawl}/configurations", new { }),
            Send(HttpMethod.Put, $"{crawl}/configurations/{id}", new { }),
            Send(HttpMethod.Post, $"{crawl}/jobs", new { }),
            Send(HttpMethod.Post, $"{crawl}/jobs/{t.CrawlJobId}/cancel"),
            Send(HttpMethod.Put, $"{crawl}/schedule", new { frequency = "Manual" }),
            Send(HttpMethod.Post, schedules, scheduleBody),
            Send(HttpMethod.Put, $"{schedules}/{id}", scheduleBody),
            Send(HttpMethod.Patch, $"{schedules}/{id}/status", new { status = "Disabled" }),
            Send(HttpMethod.Delete, $"{schedules}/{id}")
        };

        foreach (var request in writes)
        {
            var label = $"{request.Method} {request.RequestUri}";
            (await viewer.SendAsync(request)).StatusCode.Should().Be(HttpStatusCode.Forbidden, label);
        }
    }

    [SqlServerFact]
    public async Task CrawlReads_StillWork_AndAMemberCanStillWrite()
    {
        var t = await _db.SeedTenantAsync();
        var viewer = Client(t.OrganizationId, "Viewer");
        var member = Client(t.OrganizationId, "Member");
        var crawl = $"/api/v1/websites/{t.WebsiteId}/crawl";

        foreach (var url in new[] { $"{crawl}/status", $"{crawl}/jobs", $"{crawl}/jobs/{t.CrawlJobId}", $"{crawl}/configurations" })
        {
            var response = await viewer.GetAsync(url);
            response.StatusCode.Should().Be(HttpStatusCode.OK, $"{url}: {await response.Content.ReadAsStringAsync()}");
        }

        var saved = await member.SendAsync(Send(HttpMethod.Put, $"{crawl}/schedule", new { frequency = "Manual" }));
        saved.StatusCode.Should().Be(HttpStatusCode.OK, await saved.Content.ReadAsStringAsync());
    }

    /// <summary>
    /// GAP-03: the OrgMember policy lets a Member through on every crawl write route. The handler may still answer 404/409/422 for the seed
    /// data, so only the policy outcome (not 401/403) is asserted.
    /// </summary>
    [SqlServerFact]
    public async Task EveryCrawlWriteRoute_IsNotForbidden_ForAMember()
    {
        var t = await _db.SeedTenantAsync();
        var member = Client(t.OrganizationId, "Member");
        var crawl = $"/api/v1/websites/{t.WebsiteId}/crawl";

        var writes = new[]
        {
            Send(HttpMethod.Put, $"{crawl}/configurations", new { }),
            Send(HttpMethod.Put, $"{crawl}/configurations/{Guid.NewGuid()}", new { }),
            Send(HttpMethod.Post, $"{crawl}/jobs", new { }),
            Send(HttpMethod.Post, $"{crawl}/jobs/{t.CrawlJobId}/cancel"),
            Send(HttpMethod.Put, $"{crawl}/schedule", new { frequency = "Manual" })
        };

        foreach (var request in writes)
        {
            var label = $"{request.Method} {request.RequestUri}";
            var status = (await member.SendAsync(request)).StatusCode;
            status.Should().NotBe(HttpStatusCode.Forbidden, label).And.NotBe(HttpStatusCode.Unauthorized, label);
        }
    }
}

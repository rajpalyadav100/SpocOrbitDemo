using System.Net;
using SpocOrbit.Platform.Tests.TestSupport;
using FluentAssertions;
using Xunit;

namespace SpocOrbit.Platform.Tests.WebApi;

public sealed class PingEndpointTests : IClassFixture<SpocOrbitWebApplicationFactory>
{
    private readonly SpocOrbitWebApplicationFactory _factory;

    public PingEndpointTests(SpocOrbitWebApplicationFactory factory) => _factory = factory;

    [Fact]
    public async Task Ping_ReturnsOkAndGreeting()
    {
        var client = _factory.CreateClient();
        var response = await client.GetAsync("/api/v1/ping?name=SPOCDEV");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await response.Content.ReadAsStringAsync();
        body.Should().Contain("SPOCDEV");
    }
}

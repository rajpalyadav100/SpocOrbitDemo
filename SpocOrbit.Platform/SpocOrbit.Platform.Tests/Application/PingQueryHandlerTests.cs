using SpocOrbit.Platform.Application.Queries.Ping;
using SpocOrbit.Platform.Domain.Abstractions;
using FluentAssertions;
using Xunit;

namespace SpocOrbit.Platform.Tests.Application;

public sealed class PingQueryHandlerTests
{
    private sealed class FixedClock : IClock
    {
        public DateTimeOffset UtcNow => new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
    }

    [Fact]
    public async Task Handle_WithName_ReturnsPersonalisedSuccess()
    {
        var handler = new PingQueryHandler(new FixedClock());
        var result = await handler.Handle(new PingQuery("SPOCDEV"), CancellationToken.None);

        result.Success.Should().BeTrue();
        result.Payload!.Message.Should().Contain("SPOCDEV");
        result.Payload.ServerTimeUtc.Year.Should().Be(2026);
    }

    [Fact]
    public async Task Handle_WithoutName_FallsBackToWorld()
    {
        var handler = new PingQueryHandler(new FixedClock());
        var result = await handler.Handle(new PingQuery(null), CancellationToken.None);
        result.Payload!.Message.Should().Contain("world");
    }
}

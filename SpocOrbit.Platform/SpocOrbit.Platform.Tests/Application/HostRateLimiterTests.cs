using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using SpocOrbit.Platform.Application.Crawling;
using SpocOrbit.Platform.Tests.TestSupport;
using Xunit;

namespace SpocOrbit.Platform.Tests.Application;

/// <summary>GAP-25: the gate-aware <see cref="HostRateLimiter"/> paces through the shared store, keeps over-long hosts in-process, and falls back to
/// in-process pacing for good once the store fails (no network, no DB; a high rate keeps the waits negligible).</summary>
public sealed class HostRateLimiterTests
{
    private static HostRateLimiter Limiter(FakeHostRateGate gate) => new(1000, gate, NullLogger.Instance, "Test");

    [Fact]
    public async Task WaitAsync_WithSharedGate_ReservesLowerCaseHostOnEveryCall()
    {
        var gate = new FakeHostRateGate();
        var limiter = Limiter(gate);

        await limiter.WaitAsync("Blog.Example.COM", CancellationToken.None);
        await limiter.WaitAsync("blog.example.com", CancellationToken.None);

        gate.Hosts.Should().Equal("blog.example.com", "blog.example.com");
    }

    [Fact]
    public async Task WaitAsync_HostLongerThanKeyColumn_IsPacedInProcess()
    {
        var gate = new FakeHostRateGate();

        await Limiter(gate).WaitAsync(new string('a', HostRateLimiter.MaxSharedHostKeyLength + 1) + ".com", CancellationToken.None);

        gate.Hosts.Should().BeEmpty();
    }

    [Fact]
    public async Task WaitAsync_GateFails_DoesNotThrowAndStaysInProcessAfterwards()
    {
        var gate = new FakeHostRateGate { Throw = true };
        var limiter = Limiter(gate);

        await FluentActions.Awaiting(() => limiter.WaitAsync("example.com", CancellationToken.None)).Should().NotThrowAsync();
        gate.Throw = false;
        await limiter.WaitAsync("example.com", CancellationToken.None);

        gate.Hosts.Should().BeEmpty("after one failure this limiter paces in-process");
    }
}

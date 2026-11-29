using SpocOrbit.Platform.Domain.Crawling;
using SpocOrbit.Platform.Domain.Enum;
using FluentAssertions;
using Xunit;

namespace SpocOrbit.Platform.Tests.Application;

public sealed class CrawlStateMachineTests
{
    [Theory]
    [InlineData(CrawlJobStatus.Pending, CrawlJobStatus.Running)]
    [InlineData(CrawlJobStatus.Pending, CrawlJobStatus.Cancelled)]
    [InlineData(CrawlJobStatus.Running, CrawlJobStatus.Completed)]
    [InlineData(CrawlJobStatus.Running, CrawlJobStatus.Failed)]
    [InlineData(CrawlJobStatus.Running, CrawlJobStatus.Cancelled)]
    public void CanTransition_ValidMoves_True(CrawlJobStatus from, CrawlJobStatus to)
        => CrawlStateMachine.CanTransition(from, to).Should().BeTrue();

    [Theory]
    [InlineData(CrawlJobStatus.Pending, CrawlJobStatus.Completed)]   // must run first
    [InlineData(CrawlJobStatus.Completed, CrawlJobStatus.Running)]   // terminal
    [InlineData(CrawlJobStatus.Failed, CrawlJobStatus.Running)]      // terminal
    [InlineData(CrawlJobStatus.Cancelled, CrawlJobStatus.Pending)]   // terminal
    [InlineData(CrawlJobStatus.Running, CrawlJobStatus.Pending)]     // no going back
    public void CanTransition_InvalidMoves_False(CrawlJobStatus from, CrawlJobStatus to)
        => CrawlStateMachine.CanTransition(from, to).Should().BeFalse();

    [Theory]
    [InlineData(CrawlJobStatus.Completed, true)]
    [InlineData(CrawlJobStatus.Failed, true)]
    [InlineData(CrawlJobStatus.Cancelled, true)]
    [InlineData(CrawlJobStatus.Pending, false)]
    [InlineData(CrawlJobStatus.Running, false)]
    public void IsTerminal(CrawlJobStatus status, bool expected)
        => CrawlStateMachine.IsTerminal(status).Should().Be(expected);
}

using FluentAssertions;
using SpocOrbit.Platform.Application.Services;
using SpocOrbit.Platform.Tests.TestSupport;
using Xunit;

namespace SpocOrbit.Platform.Tests.Application;

/// <summary>GAP-25: the stale host slot cleanup delegates to the gate with a safe retention (never below one hour) and a bounded batch size.</summary>
public sealed class HostRateSlotMaintenanceServiceTests
{
    [Fact]
    public async Task PurgeStaleSlotsAsync_PassesRetentionAndBatch_AndReturnsDeletedCount()
    {
        var gate = new FakeHostRateGate { DeletedRows = 7 };

        var deleted = await new HostRateSlotMaintenanceService(gate).PurgeStaleSlotsAsync(TimeSpan.FromHours(24), 1000);

        deleted.Should().Be(7);
        gate.LastDelete.Should().Be((TimeSpan.FromHours(24), 1000));
    }

    [Fact]
    public async Task PurgeStaleSlotsAsync_RetentionBelowOneHourAndOversizedBatch_AreClamped()
    {
        var gate = new FakeHostRateGate();

        await new HostRateSlotMaintenanceService(gate).PurgeStaleSlotsAsync(TimeSpan.FromMinutes(1), 1_000_000);

        gate.LastDelete.Should().Be((HostRateSlotMaintenanceService.MinRetention, 5000));
    }
}

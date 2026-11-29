using SpocOrbit.Platform.Application.Ports.Out;

namespace SpocOrbit.Platform.Tests.TestSupport;

/// <summary>
/// GAP-15/GAP-25: in-memory shared host rate gate. Records every reserved host key and returns no wait; <see cref="Throw"/> simulates an
/// unavailable store. <see cref="DeleteStaleAsync"/> records its arguments and returns <see cref="DeletedRows"/>.
/// </summary>
internal sealed class FakeHostRateGate : IHostRateGate
{
    public readonly List<string> Hosts = new();
    public bool Throw;
    public int DeletedRows;
    public (TimeSpan OlderThan, int BatchSize)? LastDelete;

    public Task<TimeSpan> ReserveAsync(string hostKey, TimeSpan interval, CancellationToken ct = default)
    {
        if (Throw) throw new InvalidOperationException("store unavailable");
        lock (Hosts) Hosts.Add(hostKey);
        return Task.FromResult(TimeSpan.Zero);
    }

    public Task<int> DeleteStaleAsync(TimeSpan olderThan, int batchSize, CancellationToken ct = default)
    {
        LastDelete = (olderThan, batchSize);
        return Task.FromResult(DeletedRows);
    }
}

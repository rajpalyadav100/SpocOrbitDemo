using System.Diagnostics;
using FluentAssertions;
using Xunit;

namespace SpocOrbit.Platform.Tests.Infrastructure;

/// <summary>
/// GAP-25: the shared per-host rate gate against a real SQL Server (skipped unless SPOCORBIT_TEST_SQLSERVER is set). Covers what the in-memory fakes
/// cannot: concurrent callers (as several runner processes would be) together reserve slots one interval apart, including the concurrent first insert of
/// a new host, and the stale-slot cleanup deletes only rows older than the retention.
/// </summary>
[Collection(LiveSqlServerCollection.Name)]
public sealed class HostRateGateLiveSqlTests
{
    private readonly LiveSqlServerFixture _db;

    public HostRateGateLiveSqlTests(LiveSqlServerFixture db) => _db = db;

    private static string NewHost() => $"gap25-{Guid.NewGuid():N}.example.com";

    [SqlServerFact]
    public async Task ReserveAsync_ConcurrentCallersOnOneNewHost_TogetherStayWithinTheRate()
    {
        const int callers = 10;
        var interval = TimeSpan.FromSeconds(1); // 1 request per second
        var host = NewHost();

        var clock = Stopwatch.StartNew();
        var waits = await Task.WhenAll(Enumerable.Range(0, callers).Select(_ => _db.HostRateGate.ReserveAsync(host, interval)));
        clock.Stop();

        // Every caller got its own slot: the furthest one is (callers - 1) intervals out, less the time the calls themselves took.
        waits.Max().Should().BeGreaterThanOrEqualTo(interval * (callers - 1) - clock.Elapsed - TimeSpan.FromMilliseconds(100));
        (await _db.ScalarAsync<int>("SELECT COUNT(*) FROM dbo.crawl_host_rate_slots WHERE host_key = @h", ("@h", host)))
            .Should().Be(1, "the concurrent first insert creates one row");
        (await _db.ScalarAsync<long>(
                "SELECT DATEDIFF_BIG(MILLISECOND, SYSDATETIMEOFFSET(), next_slot_at) FROM dbo.crawl_host_rate_slots WHERE host_key = @h", ("@h", host)))
            .Should().BeGreaterThanOrEqualTo((long)(interval * callers - clock.Elapsed).TotalMilliseconds - 100, "the next free slot is one interval per reservation out");
    }

    [SqlServerFact]
    public async Task DeleteStaleAsync_RemovesOnlySlotsOlderThanTheRetention()
    {
        var stale = NewHost();
        var fresh = NewHost();
        await _db.ExecuteAsync(
            """
            INSERT INTO dbo.crawl_host_rate_slots (host_key, next_slot_at) VALUES (@stale, DATEADD(DAY, -2, SYSDATETIMEOFFSET()));
            INSERT INTO dbo.crawl_host_rate_slots (host_key, next_slot_at) VALUES (@fresh, SYSDATETIMEOFFSET());
            """,
            ("@stale", stale), ("@fresh", fresh));

        var deleted = await _db.HostRateGate.DeleteStaleAsync(TimeSpan.FromDays(1), 1000);

        deleted.Should().BeGreaterThanOrEqualTo(1);
        (await _db.ScalarAsync<int>("SELECT COUNT(*) FROM dbo.crawl_host_rate_slots WHERE host_key = @h", ("@h", stale))).Should().Be(0);
        (await _db.ScalarAsync<int>("SELECT COUNT(*) FROM dbo.crawl_host_rate_slots WHERE host_key = @h", ("@h", fresh))).Should().Be(1);
    }
}

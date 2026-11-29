using SpocOrbit.Platform.Application.Ports.Out;
using SpocOrbit.Platform.Infrastructure.PersistentAdapters.SqlServer;

namespace SpocOrbit.Platform.Infrastructure.Repositories;

/// <summary>
/// GAP-15: shared per-host request pacing in crawl_host_rate_slots (one row per host, holding the next free slot). Each reservation
/// is one atomic round trip, so every runner process together stays within the per-host rate. Database time is used for the slot
/// math (no clock skew between hosts). Not tenant data: the host is paced across all organizations on purpose.
/// </summary>
public sealed class HostRateGateRepository : IHostRateGate
{
    private readonly DapperDataAccess _db;
    public HostRateGateRepository(DapperDataAccess db) => _db = db;

    public async Task<TimeSpan> ReserveAsync(string hostKey, TimeSpan interval, CancellationToken ct = default)
    {
        var intervalMs = (int)Math.Clamp(Math.Ceiling(interval.TotalMilliseconds), 1, int.MaxValue);

        // Advance the host's slot by one interval and return the slot taken (now, or the already reserved future slot). The first
        // request for a host inserts its row; a concurrent first insert (2601/2627) falls back to the same atomic UPDATE.
        var waitMs = await _db.QuerySingleOrDefaultAsync<long>(
            """
            SET NOCOUNT ON;
            DECLARE @now DATETIMEOFFSET(3) = SYSDATETIMEOFFSET();
            DECLARE @slot TABLE (slot_at DATETIMEOFFSET(3) NOT NULL);

            UPDATE crawl_host_rate_slots WITH (UPDLOCK, ROWLOCK)
            SET next_slot_at = DATEADD(MILLISECOND, @intervalMs, CASE WHEN next_slot_at > @now THEN next_slot_at ELSE @now END),
                updated_at = SYSDATETIMEOFFSET()
            OUTPUT CASE WHEN deleted.next_slot_at > @now THEN deleted.next_slot_at ELSE @now END INTO @slot
            WHERE host_key = @hostKey;

            IF NOT EXISTS (SELECT 1 FROM @slot)
            BEGIN
                BEGIN TRY
                    INSERT INTO crawl_host_rate_slots (host_key, next_slot_at) VALUES (@hostKey, DATEADD(MILLISECOND, @intervalMs, @now));
                    INSERT INTO @slot (slot_at) VALUES (@now);
                END TRY
                BEGIN CATCH
                    IF ERROR_NUMBER() NOT IN (2601, 2627) THROW;

                    UPDATE crawl_host_rate_slots WITH (UPDLOCK, ROWLOCK)
                    SET next_slot_at = DATEADD(MILLISECOND, @intervalMs, CASE WHEN next_slot_at > @now THEN next_slot_at ELSE @now END),
                        updated_at = SYSDATETIMEOFFSET()
                    OUTPUT CASE WHEN deleted.next_slot_at > @now THEN deleted.next_slot_at ELSE @now END INTO @slot
                    WHERE host_key = @hostKey;
                END CATCH
            END

            SELECT TOP (1) DATEDIFF_BIG(MILLISECOND, @now, slot_at) FROM @slot;
            """,
            new { hostKey, intervalMs }, ct);

        return waitMs > 0 ? TimeSpan.FromMilliseconds(waitMs) : TimeSpan.Zero;
    }

    /// <summary>Upper bound on delete statements per call, so one cleanup never runs unbounded.</summary>
    private const int MaxDeleteBatches = 100;

    /// <summary>
    /// GAP-25: batched delete of slots older than <paramref name="olderThan"/> (database time). A deleted host that is fetched again is simply
    /// re-inserted by <see cref="ReserveAsync"/>, which already handles the concurrent first insert.
    /// </summary>
    public async Task<int> DeleteStaleAsync(TimeSpan olderThan, int batchSize, CancellationToken ct = default)
    {
        var olderThanSeconds = (int)Math.Clamp(Math.Ceiling(olderThan.TotalSeconds), 1, int.MaxValue);
        var batch = Math.Clamp(batchSize, 1, 5000);
        var total = 0;

        for (var i = 0; i < MaxDeleteBatches; i++)
        {
            var deleted = await _db.ExecuteAsync(
                """
                DELETE TOP (@batch) FROM crawl_host_rate_slots
                WHERE next_slot_at < DATEADD(SECOND, -@olderThanSeconds, SYSDATETIMEOFFSET());
                """,
                new { batch, olderThanSeconds }, ct);
            total += deleted;
            if (deleted < batch) break;
        }

        return total;
    }
}

# GAP-25: Shared per-host crawl rate limit (BE)

Status: implemented. Not yet built or tested (the story asked for code only).

## What changed
- **One host budget for every fetcher.** `HostRateLimiter` has a second constructor that takes an `IHostRateGate`. `WaitAsync(host, ct)` is unchanged, so call sites are unchanged.
  - With a gate, each wait reserves the host's next slot in `crawl_host_rate_slots`. The key is the host in lower case, the same key the crawl runner uses, so crawl, backlink, discovery and link/image validation share **one budget per host** across all processes and organizations.
  - These cases stay in-process: hosts longer than 255 characters (`HostRateLimiter.MaxSharedHostKeyLength`), a rate of 0 or less, no gate, and `Crawler:SharedHostRateLimit = false`.
  - If the gate fails, the limiter logs one Warning (caller label only, no host or URL) and paces in-process from then on. Pacing never fails a run.
- **Callers wired.** `BacklinkExecutionService` and `DiscoveryExecutionService` take an optional `IHostRateGate`. `LinkImageValidator` takes an optional `IHostRateGate` and `CrawlerOptions`. DI resolves both, because they are already registered. The per-host rate, including the capped robots `Crawl-delay`, is passed through unchanged.
- **`CrawlExecutionService` is unchanged.** Its `PaceAsync` already used the gate (GAP-15).
- **Stale slot cleanup.**
  - `IHostRateGate.DeleteStaleAsync` runs a batched `DELETE TOP (n)` using database time, with at most 100 batches per call.
  - New `IHostRateSlotMaintenanceService` / `HostRateSlotMaintenanceService`. Retention is never below 1 h, and the batch size is clamped to 1..5000. The service is exposed on `IServiceContainer`.
  - `AuditMaintenanceWorker` runs it at most once per interval per instance, in its own DI scope and its own try/catch. It does not depend on `CleanupEnabled`, because this table is not tenant data. A host whose row was deleted is re-inserted on its next fetch.
- **Live-SQL proof (needs `SPOCORBIT_TEST_SQLSERVER`).**
  - In `CrawlJobClaimLiveSqlTests`: 6 concurrent claimers of a lease-expired job, and of a stale pre-lease job, give exactly one winner each.
  - In `HostRateGateLiveSqlTests`: concurrent reservations on one new host make one row and take one slot each. Cleanup deletes only rows older than the retention.

## Options (in-code defaults; `appsettings` unchanged)
`Audit:Maintenance`:
- `HostRateSlotCleanupEnabled` (true)
- `HostRateSlotRetentionHours` (24, at least 1)
- `HostRateSlotCleanupIntervalMinutes` (60, at least 5)
- `HostRateSlotCleanupBatchSize` (1000)

`Crawler:SharedHostRateLimit` now also covers backlink, discovery and link/image pacing.

## Schema
None. `crawl_host_rate_slots` comes from V091. No index on `next_slot_at`: it is updated on every reservation, and the cleanup is an hourly batched scan of small rows.

## Contracts (Breaking Change Check)
- API, DTOs and the frontend: unchanged.
- `Ports/Out` `IHostRateGate`: `DeleteStaleAsync` added. The repository and the test fake (now shared in `TestSupport/HostRateGateFakes.cs`) implement it.
- `Ports/In`: `IHostRateSlotMaintenanceService` is new. `IServiceContainer` / `ServiceContainer` have a new member and a new constructor argument, which only DI uses.
- Service constructors: the new parameters are optional.

## Known limitations / follow-ups
- Every paced fetch adds one database round trip. Watch DB load and blocking from `LinkImageValidator`, which checks many external URLs concurrently.
- Each reservation advances the slot by its own caller's interval. A caller that does not honour robots `Crawl-delay` (link/image validation) can reserve faster than the delay a backlink or discovery run applies.
- A single wait has no upper bound. It is limited only by the run's token, the same as the crawl runner.
- Staging check still to do: run two app instances against one host and confirm the combined rate is no more than the configured rps.

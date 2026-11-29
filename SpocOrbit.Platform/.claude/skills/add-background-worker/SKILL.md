---
name: add-background-worker
description: Add a polling BackgroundService worker following the crawl scheduler/runner pattern (Enabled flag, scope per iteration, atomic claim). Use when a story needs scheduled or queued background processing.
---

# Add Background Worker

Scope: only the worker the story needs. References: `WebApi/Workers/CrawlRunnerWorker.cs`, `CrawlSchedulerWorker.cs`, `CrawlRunnerOptions.cs`, `CrawlSchedulerOptions.cs`.

## Steps
1. Options class with `SectionName`, `Enabled` and `PollIntervalSeconds` (bound under e.g. `Crawler:<Name>`); add defaults to `appsettings.json` and shorter intervals to `appsettings.Development.json`.
2. Worker: `BackgroundService` using `PeriodicTimer`; return immediately if not `Enabled`; each iteration `CreateAsyncScope()` and resolve application services; wrap the iteration in try/catch and log, never let the exception stop the loop; honour the cancellation token.
3. Put the logic in an Application service behind a port (testable without the host), not in the worker.
4. Claiming work: use an atomic repository operation (`UPDATE ... OUTPUT ... WHERE id = (SELECT TOP (1) ... WITH (UPDLOCK, READPAST, ROWLOCK))` or a `TryClaim...` method). Make creation idempotent with a deterministic key; one failing item must not stop the batch.
5. Register with `AddHostedService` and `Configure<Options>` in WebApi `Startup`/`BuilderExtensions`.
6. Anything fetching external URLs uses `IPageFetcher`/`SsrfGuard`.

## Checklist
- Safe to run on multiple instances.
- Can be disabled per instance through configuration.
- Log at Information for start/stop, Warning/Error for failures, no secrets.

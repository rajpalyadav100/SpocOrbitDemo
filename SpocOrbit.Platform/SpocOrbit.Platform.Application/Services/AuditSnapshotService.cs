using System.Text.Json;
using Microsoft.Extensions.Logging;
using SpocOrbit.Platform.Application.AuditHistory;
using SpocOrbit.Platform.Application.Models.AuditHistory;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Application.Ports.Out;
using SpocOrbit.Platform.Domain.Abstractions;
using SpocOrbit.Platform.Domain.Constants;
using SpocOrbit.Platform.Domain.Enum;

namespace SpocOrbit.Platform.Application.Services;

/// <summary>
/// DG-ON-013 F1.1/F1.5/F1.7: after an audit completes successfully, stores the immutable snapshot (copy of the audit's findings,
/// counts, rule-set version, timestamps) and then classifies each issue against its lifecycle history.
/// Failed and cancelled audits never produce a snapshot (no partial snapshots in this release).
/// </summary>
public sealed class AuditSnapshotService : IAuditSnapshotService
{
    private readonly IAuditSnapshotRepository _snapshots;
    private readonly ICrawlJobRepository _jobs;
    private readonly IClock _clock;
    private readonly ILogger<AuditSnapshotService> _logger;

    public AuditSnapshotService(IAuditSnapshotRepository snapshots, ICrawlJobRepository jobs, IClock clock, ILogger<AuditSnapshotService> logger)
    {
        _snapshots = snapshots;
        _jobs = jobs;
        _clock = clock;
        _logger = logger;
    }

    public async Task CreateForCompletedJobAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, CancellationToken ct = default,
        IReadOnlySet<string>? finishedModules = null)
    {
        try
        {
            var job = await _jobs.GetAsync(organizationId, crawlJobId, ct);
            if (job is null || job.WebsiteId != websiteId || job.Status != (int)CrawlJobStatus.Completed)
            {
                _logger.LogInformation("Audit snapshot skipped for crawl job {JobId}: job missing or not Completed", crawlJobId);
                return;
            }

            var now = _clock.UtcNow;
            var completed = job.CompletedAt ?? now;
            var metrics = JsonSerializer.Serialize(new
            {
                pagesDiscovered = job.PagesDiscovered,
                pagesSkipped = job.PagesSkipped,
                pagesFailed = job.PagesFailed,
                requestedAt = job.RequestedAt,
                durationSeconds = job.StartedAt is { } started ? (int?)Math.Max(0, (int)(completed - started).TotalSeconds) : null,
                stoppedEarlyNote = job.Error
            });

            var snapshotId = await _snapshots.CreateSnapshotAsync(new NewSnapshot(
                organizationId, websiteId, crawlJobId,
                $"AUD-{completed.UtcDateTime:yyyyMMdd}-{crawlJobId.ToString("N")[..6].ToUpperInvariant()}",
                job.ScheduleId is null ? "Manual" : "Scheduled",
                string.IsNullOrWhiteSpace(job.RuleSetVersion) ? "unknown" : job.RuleSetVersion!,
                Math.Max(job.PagesDiscovered, job.PagesCrawled), job.PagesCrawled, job.StartedAt, job.CompletedAt, now, metrics), ct);

            if (snapshotId is not { } id)
            {
                return; // already snapshotted (idempotent)
            }

            var present = await _snapshots.GetPresentIssuesAsync(organizationId, id, ct);
            var states = (await _snapshots.GetStatesForSnapshotAsync(organizationId, websiteId, id, ct))
                .ToDictionary(s => s.Fingerprint, StringComparer.Ordinal);
            var absent = await _snapshots.GetResolvableAbsentStatesAsync(organizationId, websiteId, id, crawlJobId, ct);
            if (finishedModules is not null)
            {
                // GAP-38: a module that did not finish has no findings in this snapshot, so its issues' absence does not mean fixed.
                var resolvable = absent.Where(s => !PostCrawlModules.IsHeld(s.RuleCode, finishedModules)).ToList();
                if (resolvable.Count < absent.Count)
                {
                    _logger.LogInformation("Audit snapshot {SnapshotId}: {Held} absent issue(s) of unfinished post-crawl modules keep their state",
                        id, absent.Count - resolvable.Count);
                }
                absent = resolvable;
            }

            var transitions = IssueLifecycleEngine.Evaluate(present, states, absent, websiteId, crawlJobId, now);
            await _snapshots.SaveTransitionsAsync(organizationId, transitions, now, ct);
            await _snapshots.TouchPresentAsync(organizationId, websiteId, id, crawlJobId, now, ct);

            _logger.LogInformation("Audit snapshot {SnapshotId} created for crawl job {JobId} with {Issues} issue(s) and {Transitions} lifecycle transition(s)",
                id, crawlJobId, present.Count, transitions.Count);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            // Best-effort, like the regression engine: a snapshot problem must never fail or re-run the crawl.
            _logger.LogError(ex, "Audit snapshot failed for crawl job {JobId}", crawlJobId);
        }
    }
}

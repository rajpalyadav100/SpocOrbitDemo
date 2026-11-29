using System.Collections.Frozen;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using SpocOrbit.Platform.Application.Configuration;
using SpocOrbit.Platform.Application.Models.Crawl;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Application.Ports.Out;
using SpocOrbit.Platform.Domain.Abstractions;
using SpocOrbit.Platform.Domain.Constants;

namespace SpocOrbit.Platform.Application.Services;

/// <summary>
/// DG-ON-XXX: after every completed crawl, starts the website's selected On-Page analyses so no tab needs a manual "Run".
/// Stage 1 starts each selected analysis (one module declining or failing never stops the others). Stage 2 waits until the queued
/// analyses are no longer pending or running (bounded by <see cref="PostCrawlAnalysisOptions.MaxWaitMinutes"/>), then generates
/// rule-based Recommendations, which are built from those analyses' findings. Each module's outcome is kept on the run.
/// GAP-33/GAP-37: the regression comparison, the audit snapshot and the comparison's alerts/weekly report are taken here, once the
/// analyses' findings exist, instead of at crawl completion.
/// </summary>
public sealed class PostCrawlAnalysisService : IPostCrawlAnalysisService
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private readonly IPostCrawlRunRepository _runs;
    private readonly ICrawlConfigurationRepository _configs;
    private readonly IPostCrawlModuleStarter _starter;
    private readonly PostCrawlAnalysisOptions _options;
    private readonly IClock _clock;
    private readonly ILogger<PostCrawlAnalysisService> _logger;
    private readonly IAuditNotificationService? _notifications;
    private readonly IAuditSnapshotService? _snapshots;
    private readonly IRegressionEngine? _regressionEngine;
    private readonly IReportingService? _reporting;
    private readonly IAuditNotificationRepository? _moduleRuns;

    /// <param name="notifications">DG-ON-018: sends the crawl report once the run is Done (optional so existing callers keep working).</param>
    /// <param name="snapshots">GAP-33: takes the job's audit snapshot once the analyses finished (optional so existing callers keep working).</param>
    /// <param name="regressionEngine">GAP-37: compares the job's findings with the previous crawl once the analyses finished (optional).</param>
    /// <param name="reporting">GAP-37: sends critical alerts and the weekly report for that comparison once the run is Done (optional).</param>
    /// <param name="moduleRuns">
    /// GAP-38: reads each module's own run, to tell which modules finished (optional; without it no module counts as finished).
    /// </param>
    public PostCrawlAnalysisService(IPostCrawlRunRepository runs, ICrawlConfigurationRepository configs, IPostCrawlModuleStarter starter,
        PostCrawlAnalysisOptions options, IClock clock, ILogger<PostCrawlAnalysisService> logger, IAuditNotificationService? notifications = null,
        IAuditSnapshotService? snapshots = null, IRegressionEngine? regressionEngine = null, IReportingService? reporting = null,
        IAuditNotificationRepository? moduleRuns = null)
    {
        _moduleRuns = moduleRuns;
        _regressionEngine = regressionEngine;
        _reporting = reporting;
        _runs = runs;
        _configs = configs;
        _starter = starter;
        _options = options;
        _clock = clock;
        _logger = logger;
        _notifications = notifications;
        _snapshots = snapshots;
    }

    public async Task<bool> ScheduleAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, CancellationToken ct = default)
    {
        var config = await _configs.GetByWebsiteAsync(organizationId, websiteId, ct);
        var modules = ResolveModules(config?.PostCrawlModulesJson);
        if (modules.Count == 0)
        {
            _logger.LogInformation("No post-crawl analyses selected for website {WebsiteId}; crawl job {CrawlJobId} needs none", websiteId, crawlJobId);
            return false;
        }

        var now = _clock.UtcNow;
        var created = await _runs.TryCreateAsync(new PostCrawlRunRow
        {
            Id = Guid.NewGuid(), OrganizationId = organizationId, WebsiteId = websiteId, CrawlJobId = crawlJobId,
            ModulesJson = JsonSerializer.Serialize(modules, Json), Stage = PostCrawlStages.Analyses, Status = PostCrawlStatuses.Pending,
            NextAttemptAt = now, CreatedAt = now
        }, ct);

        if (created)
        {
            _logger.LogInformation("Post-crawl analyses scheduled for crawl job {CrawlJobId}: {Modules}", crawlJobId, string.Join(", ", modules));
        }
        // GAP-33: a run exists for the job either way (an existing run is the same run), so it owns the snapshot.
        return true;
    }

    public async Task<int> ProcessNextAsync(CancellationToken ct = default)
    {
        var now = _clock.UtcNow;
        var run = await _runs.ClaimNextDueAsync(now, now.AddSeconds(Math.Max(60, _options.LeaseSeconds)), ct);
        if (run is null)
        {
            return 0;
        }

        var modules = ResolveModules(run.ModulesJson);
        var results = ReadResults(run.ResultsJson);
        var target = new PostCrawlTarget(run.OrganizationId, run.WebsiteId, run.CrawlJobId);
        var attempts = run.AttemptCount + 1;

        try
        {
            if (run.Stage == PostCrawlStages.Analyses)
            {
                // Resumable: a module already recorded (e.g. before a worker crash) is not started again.
                foreach (var module in modules.Where(m => m != PostCrawlModules.Recommendations && !results.ContainsKey(m)))
                {
                    results[module] = await _starter.StartAsync(module, target, ct);
                }
                await SaveAsync(run, PostCrawlStages.WaitingForAnalyses, PostCrawlStatuses.Pending, results, 0, WaitPoll(), null, ct);
                return 1;
            }

            // WaitingForAnalyses: recommendations are built from the analyses' findings, and (DG-ON-018) the crawl email reports every
            // selected module's final result, so always wait until the queued analyses finished (bounded by MaxWaitMinutes).
            var waitedTooLong = _clock.UtcNow - run.CreatedAt >= TimeSpan.FromMinutes(Math.Max(1, _options.MaxWaitMinutes));
            if (!waitedTooLong && await _runs.CountActiveModuleRunsAsync(run.OrganizationId, run.CrawlJobId, ct) > 0)
            {
                await SaveAsync(run, PostCrawlStages.WaitingForAnalyses, PostCrawlStatuses.Pending, results, 0, WaitPoll(), null, ct);
                return 1;
            }
            if (waitedTooLong)
            {
                _logger.LogWarning("Post-crawl run {RunId}: analyses still running after {Minutes} minutes; continuing", run.Id, _options.MaxWaitMinutes);
            }

            if (modules.Contains(PostCrawlModules.Recommendations) && !results.ContainsKey(PostCrawlModules.Recommendations))
            {
                results[PostCrawlModules.Recommendations] = await _starter.StartAsync(PostCrawlModules.Recommendations, target, ct);
            }

            var status = results.Values.Any(r => r.Outcome == PostCrawlModuleOutcome.Failed)
                ? PostCrawlStatuses.CompletedWithErrors
                : PostCrawlStatuses.Completed;
            // GAP-37: compare now that the analyses' findings exist. GAP-33: snapshot before Done is saved (a crash in between retries
            // the stage; comparison and snapshot are idempotent per job) and before the crawl emails, which read its totals and lifecycle counts.
            // GAP-38: only modules that finished may resolve their issues.
            var finished = await ReadFinishedModulesAsync(run, results, ct);
            await RunComparisonAsync(run, finished, ct);
            await TakeSnapshotAsync(run, finished, ct);
            await SaveAsync(run, PostCrawlStages.Done, status, results, 0, _clock.UtcNow, _clock.UtcNow, ct);
            _logger.LogInformation("Post-crawl run {RunId} for crawl job {CrawlJobId} finished: {Status}", run.Id, run.CrawlJobId, status);
            await ProcessComparisonAsync(run, ct);
            await NotifyReportAsync(run, ct);
            return 1;
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw; // shutdown: the lease expires and the run is claimed again
        }
        catch (Exception ex)
        {
            // Infrastructure failure (e.g. database): keep what was recorded and retry later, up to MaxAttempts.
            var giveUp = attempts >= Math.Max(1, _options.MaxAttempts);
            _logger.LogError(ex, "Post-crawl run {RunId} failed (attempt {Attempt}){GiveUp}", run.Id, attempts, giveUp ? "; giving up" : "; will retry");
            await SaveAsync(run, giveUp ? PostCrawlStages.Done : run.Stage, giveUp ? PostCrawlStatuses.Failed : PostCrawlStatuses.Pending,
                results, attempts, WaitPoll(), giveUp ? _clock.UtcNow : null, ct);
            if (giveUp)
            {
                // GAP-33/GAP-37: the crawl itself completed, so it still gets its comparison, snapshot and alerts/weekly report
                // (with whatever findings exist) before the emails.
                var finished = await ReadFinishedModulesAsync(run, results, ct); // GAP-38
                await RunComparisonAsync(run, finished, ct);
                await TakeSnapshotAsync(run, finished, ct);
                await ProcessComparisonAsync(run, ct);
                await NotifyReportAsync(run, ct);
            }
            return 1;
        }
    }

    /// <summary>
    /// GAP-37: the job's regression comparison (DG-MON-001), deferred from crawl completion so the post-crawl analyses' findings are included.
    /// <see cref="IRegressionEngine.RunComparisonAsync"/> never throws and replaces the job's comparison on a re-run (idempotent per job).
    /// </summary>
    private Task RunComparisonAsync(PostCrawlRunRow run, IReadOnlySet<string> finishedModules, CancellationToken ct) =>
        _regressionEngine is null
            ? Task.CompletedTask
            : _regressionEngine.RunComparisonAsync(run.OrganizationId, run.WebsiteId, run.CrawlJobId, ct, finishedModules);

    /// <summary>
    /// GAP-37: critical alerts and the weekly report for the comparison just saved (DG-MON-002). Never throws; deliveries are deduplicated
    /// per comparison, so a retry does not send twice.
    /// </summary>
    private Task ProcessComparisonAsync(PostCrawlRunRow run, CancellationToken ct) =>
        _reporting is null ? Task.CompletedTask : _reporting.ProcessComparisonAsync(run.OrganizationId, run.WebsiteId, ct);

    /// <summary>
    /// GAP-33: the job's audit snapshot and issue lifecycle, deferred from crawl completion so the post-crawl analyses' findings are included.
    /// <see cref="IAuditSnapshotService.CreateForCompletedJobAsync"/> is best-effort and a no-op when the job already has a snapshot.
    /// </summary>
    private Task TakeSnapshotAsync(PostCrawlRunRow run, IReadOnlySet<string> finishedModules, CancellationToken ct) =>
        _snapshots is null
            ? Task.CompletedTask
            : _snapshots.CreateForCompletedJobAsync(run.OrganizationId, run.WebsiteId, run.CrawlJobId, ct, finishedModules);

    /// <summary>
    /// GAP-38: the selected modules whose own run finished (status Done), from this run's current start outcomes and each module's run.
    /// Never throws (except on shutdown): when the module runs cannot be read, no module counts as finished, so nothing they own is resolved.
    /// </summary>
    private async Task<IReadOnlySet<string>> ReadFinishedModulesAsync(PostCrawlRunRow run, Dictionary<string, PostCrawlModuleOutcome> results,
        CancellationToken ct)
    {
        if (_moduleRuns is null)
        {
            _logger.LogWarning("Post-crawl run {RunId}: module runs are not available; no module counts as finished", run.Id);
            return FrozenSet<string>.Empty;
        }

        try
        {
            var moduleRuns = await _moduleRuns.GetJobModuleResultsAsync(run.OrganizationId, run.CrawlJobId, ct);
            // run.ResultsJson is the claimed copy; the in-memory results also hold outcomes recorded in this attempt (e.g. Recommendations).
            var current = new PostCrawlRunRow
            {
                ModulesJson = run.ModulesJson, ResultsJson = JsonSerializer.Serialize(results.Values.ToList(), Json), CompletedAt = run.CompletedAt
            };
            return PostCrawlOutcomes.FinishedModules(current, moduleRuns);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogWarning(ex, "Post-crawl run {RunId}: module runs could not be read; no module counts as finished", run.Id);
            return FrozenSet<string>.Empty;
        }
    }

    /// <summary>
    /// DG-ON-018: the run is Done, so module outcomes are final; send the crawl emails that waited for it (the consolidated crawl email and
    /// the opt-in crawl report, both with every selected module's results). Never fails the run.
    /// </summary>
    private async Task NotifyReportAsync(PostCrawlRunRow run, CancellationToken ct)
    {
        if (_notifications is null)
        {
            return;
        }
        try
        {
            await _notifications.NotifyJobFinishedAsync(run.OrganizationId, run.WebsiteId, run.CrawlJobId, ct);
            await _notifications.NotifyCrawlReportAsync(run.OrganizationId, run.WebsiteId, run.CrawlJobId, ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogWarning(ex, "Post-crawl run {RunId}: crawl report could not be sent", run.Id);
        }
    }

    /// <summary>
    /// The modules a website runs after a crawl: its saved selection (unknown codes ignored, run order kept) or, when it never chose,
    /// <see cref="PostCrawlModules.Defaults"/>. An explicitly empty selection means "run nothing".
    /// </summary>
    public static IReadOnlyList<string> ResolveModules(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return PostCrawlModules.Defaults;
        }
        try
        {
            var chosen = (JsonSerializer.Deserialize<List<string>>(json, Json) ?? new List<string>())
                .Select(PostCrawlModules.Find).Where(m => m is not null).ToHashSet();
            return PostCrawlModules.All.Where(chosen.Contains).ToList();
        }
        catch (JsonException)
        {
            return PostCrawlModules.Defaults;
        }
    }

    private DateTimeOffset WaitPoll() => _clock.UtcNow.AddSeconds(Math.Max(5, _options.WaitPollSeconds));

    private Task SaveAsync(PostCrawlRunRow run, string stage, string status, Dictionary<string, PostCrawlModuleOutcome> results, int attempts,
        DateTimeOffset nextAttemptAt, DateTimeOffset? completedAt, CancellationToken ct) =>
        _runs.SaveAsync(run.Id, stage, status, JsonSerializer.Serialize(results.Values.ToList(), Json), attempts, nextAttemptAt, completedAt, ct);

    private static Dictionary<string, PostCrawlModuleOutcome> ReadResults(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return new Dictionary<string, PostCrawlModuleOutcome>(StringComparer.Ordinal);
        }
        try
        {
            return (JsonSerializer.Deserialize<List<PostCrawlModuleOutcome>>(json, Json) ?? new List<PostCrawlModuleOutcome>())
                .GroupBy(r => r.Module, StringComparer.Ordinal)
                .ToDictionary(g => g.Key, g => g.Last(), StringComparer.Ordinal);
        }
        catch (JsonException)
        {
            return new Dictionary<string, PostCrawlModuleOutcome>(StringComparer.Ordinal);
        }
    }
}

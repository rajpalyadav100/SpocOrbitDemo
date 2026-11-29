using System.Text.Json;
using SpocOrbit.Platform.Application.Models.AuditSchedule;
using SpocOrbit.Platform.Application.Models.Crawl;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Application.Ports.Out;
using SpocOrbit.Platform.Application.Scheduling;
using SpocOrbit.Platform.Domain.Abstractions;
using SpocOrbit.Platform.Domain.Constants;
using SpocOrbit.Platform.Domain.Enum;
using SpocOrbit.Platform.Domain.Exceptions;
using Microsoft.Extensions.Logging;

namespace SpocOrbit.Platform.Application.Services;

/// <summary>
/// Executes due recurring audits (DG-CRAWL-002, extended by DG-ON-013 F2): timezone-aware next run, one run per missed period,
/// plan re-check, selected-page scope, recorded outcome (success / skipped / failed) and bounded retry with auto-disable.
/// The optional collaborators keep the original four-argument construction working.
/// </summary>
public sealed class CrawlSchedulerService : ICrawlSchedulerService
{
    private const int BatchSize = 200;
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private readonly ICrawlScheduleRepository _schedules;
    private readonly ICrawlService _crawl;
    private readonly IClock _clock;
    private readonly ILogger<CrawlSchedulerService> _logger;
    private readonly IAuditScheduleRepository? _runs;
    private readonly IEntitlementService? _entitlements;
    private readonly IAuditNotificationService? _notifications;

    public CrawlSchedulerService(
        ICrawlScheduleRepository schedules,
        ICrawlService crawl,
        IClock clock,
        ILogger<CrawlSchedulerService> logger,
        IAuditScheduleRepository? runs = null,
        IEntitlementService? entitlements = null,
        IAuditNotificationService? notifications = null)
    {
        _schedules = schedules;
        _crawl = crawl;
        _clock = clock;
        _logger = logger;
        _runs = runs;
        _entitlements = entitlements;
        _notifications = notifications;
    }

    public async Task<int> RunDueSchedulesAsync(CancellationToken ct = default)
    {
        var now = _clock.UtcNow;
        var due = await _schedules.ListDueAsync(now, BatchSize, ct);
        if (due.Count == 0)
        {
            return 0;
        }

        _logger.LogInformation("Crawl scheduler tick: {DueCount} schedule(s) due at {Now:o}", due.Count, now);

        var created = 0;
        foreach (var schedule in due)
        {
            ct.ThrowIfCancellationRequested();
            try
            {
                if (await ProcessAsync(schedule, now, ct))
                {
                    created++;
                }
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                // Isolate failures: one bad schedule must not stop the batch; the next tick retries.
                _logger.LogError(ex,
                    "Crawl scheduler failed for schedule {ScheduleId} (website {WebsiteId})",
                    schedule.Id, schedule.WebsiteId);
            }
        }
        return created;
    }

    private async Task<bool> ProcessAsync(CrawlScheduleRow schedule, DateTimeOffset now, CancellationToken ct)
    {
        var frequency = (CrawlFrequency)schedule.Frequency;
        if (frequency == CrawlFrequency.Manual || !schedule.Enabled)
        {
            return false; // defensive; ListDueAsync already filters these out
        }

        var observed = schedule.NextRunAt ?? now;

        // Missed-run policy: this occurrence runs once; the next run is the next FUTURE slot (never one catch-up run per missed period).
        // GAP-30: Monthly passes its day of month and falls back by one calendar month (not a fixed interval).
        var newNextRun = ScheduleCalculator.NextRun(frequency, schedule.Timezone, schedule.DayOfWeek, schedule.TimeOfDay, now, observed,
                             schedule.DayOfMonth)
                         ?? frequency switch
                         {
                             CrawlFrequency.Monthly => observed.AddMonths(1),
                             CrawlFrequency.Weekly => observed.AddDays(7),
                             _ => observed.AddDays(1)
                         };

        // Plan re-check: a downgrade can remove daily audits after the schedule was created.
        if (frequency == CrawlFrequency.Daily && _entitlements is not null
            && !await _entitlements.IsFeatureEnabledAsync(schedule.OrganizationId, FeatureCodes.CrawlFrequencyDaily, ct))
        {
            return await SkipAsync(schedule, observed, newNextRun, now, "Daily audits are not included in the current plan.", ct);
        }

        // Idempotency key encodes this exact occurrence, so duplicate scheduler executions (or two
        // worker instances) converge on ONE job — the (website_id, idempotency_key) unique index dedupes.
        var idempotencyKey = $"sched:{schedule.Id}:{observed.UtcDateTime.Ticks}";
        var input = BuildInput(schedule, idempotencyKey);

        // Create the job FIRST (idempotent). If this throws transiently we do NOT advance next_run,
        // so the occurrence is retried on the next tick.
        CrawlJobDto job;
        try
        {
            job = await _crawl.CreateJobAsync(schedule.OrganizationId, schedule.WebsiteId, input, ct);
        }
        catch (ForbiddenException)
        {
            // Site is not verified — skip it but still advance so we don't spin every tick; the skip is recorded.
            _logger.LogWarning("Skipped scheduled crawl for unverified website {WebsiteId} (schedule {ScheduleId})", schedule.WebsiteId, schedule.Id);
            return await SkipAsync(schedule, observed, newNextRun, now, "The website is not verified.", ct);
        }
        catch (EntitlementException ex)
        {
            // BILL-XXX: monthly scan quota used up (or the plan no longer allows it) — skip this occurrence and advance,
            // instead of retrying every tick. Scheduled scans count against the same quota as manual ones.
            _logger.LogWarning("Skipped scheduled crawl for website {WebsiteId} (schedule {ScheduleId}): plan limit {Feature}",
                schedule.WebsiteId, schedule.Id, ex.FeatureCode);
            // GAP-14: the reason names the limit that blocked the crawl (scans or crawled pages this month, or crawling not included).
            var reason = ex.FeatureCode == FeatureCodes.OnPagePagesPerMonth ? "The plan's monthly crawled-page limit has been reached."
                : ex.FeatureCode == FeatureCodes.MaxPagesPerWebsite ? "The plan does not include website crawling."
                : "The plan's monthly scan limit has been reached.";
            return await SkipAsync(schedule, observed, newNextRun, now, reason, ct);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            await RecordFailureAsync(schedule, ex, ct);
            return false;
        }

        _logger.LogInformation(
            "Scheduled crawl job {JobId} ({Status}) for website {WebsiteId} via schedule {ScheduleId}; next run {NextRun:o}",
            job.Id, job.Status, schedule.WebsiteId, schedule.Id, newNextRun);

        // Advance the schedule atomically — only the worker that still sees `observed` wins.
        var claimed = await _schedules.TryClaimDueAsync(schedule.Id, observed, newNextRun, now, ct);
        if (claimed == 0)
        {
            _logger.LogDebug("Schedule {ScheduleId} already advanced by another worker", schedule.Id);
            return false;
        }

        if (_runs is not null)
        {
            await _runs.RecordRunAsync(schedule.Id, AuditScheduleRules.RunSuccess, null, job.Id, 0, false, ct);
        }
        if (_notifications is not null)
        {
            await _notifications.NotifyScheduledRunAsync(schedule.OrganizationId, schedule.WebsiteId, schedule.Id, job.Id, ct);
        }
        return true;
    }

    /// <summary>Advances past a run that cannot happen (unverified site, plan) and records why.</summary>
    private async Task<bool> SkipAsync(CrawlScheduleRow schedule, DateTimeOffset observed, DateTimeOffset newNextRun, DateTimeOffset now, string reason, CancellationToken ct)
    {
        var claimed = await _schedules.TryClaimDueAsync(schedule.Id, observed, newNextRun, now, ct);
        if (claimed == 0)
        {
            return false;
        }
        if (_runs is not null)
        {
            await _runs.RecordRunAsync(schedule.Id, AuditScheduleRules.RunSkipped, reason, null, schedule.ConsecutiveFailures, false, ct);
        }
        return true; // the schedule advanced (as before); no job was created
    }

    /// <summary>A failed attempt leaves next_run unchanged (retried next tick); after too many consecutive failures the schedule turns itself off.</summary>
    private async Task RecordFailureAsync(CrawlScheduleRow schedule, Exception ex, CancellationToken ct)
    {
        var failures = schedule.ConsecutiveFailures + 1;
        var disable = failures >= AuditScheduleRules.MaxConsecutiveFailures;
        _logger.LogError(ex, "Scheduled audit failed for schedule {ScheduleId} (website {WebsiteId}); consecutive failures {Failures}{Disabled}",
            schedule.Id, schedule.WebsiteId, failures, disable ? "; schedule disabled" : "");

        if (_runs is not null)
        {
            // Only a generic reason is stored: exception text may contain internals.
            await _runs.RecordRunAsync(schedule.Id, AuditScheduleRules.RunFailed,
                disable ? "Disabled after repeated failures." : "The audit could not be queued; it will be retried.", null, failures, disable, ct);
        }
    }

    private static CreateCrawlJobInput BuildInput(CrawlScheduleRow schedule, string idempotencyKey)
    {
        if (schedule.PageScope == AuditScheduleRules.ScopeSelected && !string.IsNullOrWhiteSpace(schedule.SelectedPagesJson))
        {
            try
            {
                var pages = JsonSerializer.Deserialize<List<string>>(schedule.SelectedPagesJson, Json);
                if (pages is { Count: > 0 })
                {
                    // Selected pages only: seed URLs are the sole discovery source.
                    return new CreateCrawlJobInput(idempotencyKey, schedule.Id, null, new CrawlSourcesInput(false, false, true), pages);
                }
            }
            catch (JsonException)
            {
                // fall through to the saved configuration
            }
        }
        return new CreateCrawlJobInput(idempotencyKey, schedule.Id);
    }
}

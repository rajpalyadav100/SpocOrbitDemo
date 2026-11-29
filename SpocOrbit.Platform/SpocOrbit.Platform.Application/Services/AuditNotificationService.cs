using Microsoft.Extensions.Logging;
using SpocOrbit.Platform.Application.Accessibility;
using SpocOrbit.Platform.Application.Configuration;
using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Fixes;
using SpocOrbit.Platform.Application.Models.AuditHistory;
using SpocOrbit.Platform.Application.Models.AuditNotifications;
using SpocOrbit.Platform.Application.Models.Notifications;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Application.Ports.Out;
using SpocOrbit.Platform.Application.Models.Crawl;
using SpocOrbit.Platform.Domain.Abstractions;
using SpocOrbit.Platform.Domain.Constants;
using SpocOrbit.Platform.Domain.Enum;
using SpocOrbit.Platform.Domain.Exceptions;

namespace SpocOrbit.Platform.Application.Services;

/// <summary>
/// DG-ON-013 F2.4/F2.5/F2.9: audit completed / partial / failed, new / resolved / regressed issue and scheduled-run notifications.
/// Recipients are the organization's members filtered by their own preferences (failure and scheduled-run notices only go to
/// administrators). Dedupe, delivery status and retry reuse report_deliveries and IEmailSender; nothing here throws into the crawl.
/// DG-ON-018: every crawl email uses the branded <see cref="CrawlReportEmailTemplate"/>, and each member gets one consolidated email
/// per crawl (the events they want are combined) instead of one plain email per event.
/// </summary>
public sealed class AuditNotificationService : IAuditNotificationService
{
    /// <summary>Total delivery attempts (the first send plus retries).</summary>
    public const int MaxDeliveryAttempts = 3;

    private const int AdminRole = (int)OrganizationRole.Admin;

    /// <summary>GAP-16: issue types listed in the crawl email's "Top issues" section.</summary>
    public const int TopIssueLimit = 5;

    private readonly IAuditNotificationRepository _repo;
    private readonly IReportingRepository _deliveries;
    private readonly IOrganizationRepository _organizations;
    private readonly IWebsiteRepository _websites;
    private readonly ICrawlJobRepository _jobs;
    private readonly IEmailSender _email;
    private readonly IClock _clock;
    private readonly ILogger<AuditNotificationService> _logger;
    private readonly IPostCrawlRunRepository _postRuns;
    private readonly string _frontendUrl;
    private readonly string? _supportEmail;
    private readonly IEntitlementService _entitlements;

    /// <param name="reportOptions">DG-ON-018: trusted web app base URL for report links (falls back to Auth:FrontendUrl at registration).</param>
    /// <param name="emailOptions">DG-ON-018: support contact shown in the report footer (configured sender identity stays in the sender).</param>
    public AuditNotificationService(IAuditNotificationRepository repo, IReportingRepository deliveries, IOrganizationRepository organizations,
        IWebsiteRepository websites, ICrawlJobRepository jobs, IEmailSender email, IClock clock, ILogger<AuditNotificationService> logger,
        IPostCrawlRunRepository postRuns, OnPageReportExportOptions reportOptions, EmailOptions emailOptions, IEntitlementService entitlements)
    {
        _entitlements = entitlements;
        _repo = repo;
        _deliveries = deliveries;
        _organizations = organizations;
        _websites = websites;
        _jobs = jobs;
        _email = email;
        _clock = clock;
        _logger = logger;
        _postRuns = postRuns;
        _frontendUrl = reportOptions.FrontendUrl ?? string.Empty;
        _supportEmail = emailOptions.SupportEmail;
    }

    public async Task NotifyJobFinishedAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, CancellationToken ct = default)
    {
        try
        {
            if (!await EmailIncludedAsync(organizationId, ct)) return; // PLAN-FREE-001
            var job = await _jobs.GetAsync(organizationId, crawlJobId, ct);
            var website = await _websites.GetAsync(organizationId, websiteId, ct);
            if (job is null || website is null || job.WebsiteId != websiteId)
            {
                return;
            }

            // DG-ON-018: when the website runs post-crawl modules, the email waits until that run is Done so it can include every
            // selected module's results; the post-crawl worker calls this again at that point.
            var postRun = await _postRuns.GetByJobAsync(organizationId, crawlJobId, ct);
            if (postRun is not null && postRun.Stage != PostCrawlStages.Done)
            {
                return;
            }
            if (ResolveReportOutcome(job, postRun) is not { } outcome)
            {
                return; // cancelled / still running: nothing to announce
            }

            var events = new List<ReportDeliveryType>();
            LifecycleCountsRow? counts = null;
            if (outcome == CrawlReportOutcome.Failed)
            {
                events.Add(ReportDeliveryType.AuditFailed);
            }
            else
            {
                events.Add(job.PagesFailed + job.PagesSkipped > 0 ? ReportDeliveryType.AuditPartial : ReportDeliveryType.AuditCompleted);
                counts = await _repo.GetJobLifecycleCountsAsync(organizationId, crawlJobId, ct);
                if (counts.NewIssues > 0) events.Add(ReportDeliveryType.NewIssues);
                if (counts.ResolvedIssues > 0) events.Add(ReportDeliveryType.ResolvedIssues);
                if (counts.RegressedIssues > 0) events.Add(ReportDeliveryType.RegressedIssues);
                // DG-ON-017: the crawl stopped at the plan's pages-per-website allowance (not a lower configured cap).
                if (job.StopReason == nameof(CrawlStopReason.PageLimitReached)) events.Add(ReportDeliveryType.CrawlLimitReached);
            }

            // DG-ON-018: one professional email per member and crawl. The events a member wants are combined into that single
            // email (outcome, metrics, new / resolved / regressed issues, plan limit) instead of one plain email per event.
            CrawlReportModel? model = null;
            var members = await _organizations.GetMembersAsync(organizationId, ct);
            foreach (var member in members)
            {
                var pref = await _repo.GetPreferencesAsync(organizationId, member.UserId, ct);
                if (!pref.EmailEnabled || WantsReport(job, outcome, pref))
                {
                    continue; // opted out, or receives the full crawl report (with module outcomes) for this crawl instead
                }
                var wanted = events.Where(ev => IsAuthorizedRecipient(ev, member.Role) && Wants(ev, pref)).ToList();
                if (wanted.Count == 0)
                {
                    continue;
                }

                // Built before the reservation: a build failure must not leave a reserved (Pending) delivery that blocks a later send.
                model ??= await BuildReportAsync(organizationId, website, job, postRun, outcome, ct, counts);

                // One email per (user, crawl): the first wanted event is the dedupe key, so a repeat call finds the same key.
                var primary = wanted[0];
                var deliveryId = await _deliveries.TryReserveDeliveryAsync(organizationId, websiteId, member.UserId, primary, $"{primary}:{crawlJobId}", null, null, ct);
                if (deliveryId is null)
                {
                    continue;
                }

                var (subject, html, text) = CrawlReportEmailTemplate.Build(model, _frontendUrl, _supportEmail);
                await SendAndRecordAsync(deliveryId.Value, member.Email, member.DisplayName, subject, html, text, ct);
            }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Audit notifications failed for crawl job {JobId}", crawlJobId);
        }
    }

    public async Task NotifyScheduledRunAsync(Guid organizationId, Guid websiteId, Guid scheduleId, Guid crawlJobId, CancellationToken ct = default)
    {
        try
        {
            if (!await EmailIncludedAsync(organizationId, ct)) return; // PLAN-FREE-001
            var job = await _jobs.GetAsync(organizationId, crawlJobId, ct);
            var website = await _websites.GetAsync(organizationId, websiteId, ct);
            if (job is null || website is null)
            {
                return;
            }
            const ReportDeliveryType ev = ReportDeliveryType.ScheduledRun;
            var members = await _organizations.GetMembersAsync(organizationId, ct);
            foreach (var member in members)
            {
                if (!IsAuthorizedRecipient(ev, member.Role))
                {
                    continue;
                }
                var pref = await _repo.GetPreferencesAsync(organizationId, member.UserId, ct);
                if (!pref.EmailEnabled || !Wants(ev, pref))
                {
                    continue;
                }

                // One notification per (user, scheduled run): the unique dedupe key on report_deliveries is the hard guarantee.
                var deliveryId = await _deliveries.TryReserveDeliveryAsync(organizationId, websiteId, member.UserId, ev, $"{ev}:{crawlJobId}", null, null, ct);
                if (deliveryId is null)
                {
                    continue;
                }

                var (subject, html, text) = ComposeScheduledRun(website);
                await SendAndRecordAsync(deliveryId.Value, member.Email, member.DisplayName, subject, html, text, ct);
            }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Scheduled-run notification failed for schedule {ScheduleId}", scheduleId);
        }
    }

    /// <summary>DG-ON-018: the scheduled-run notice in the same branded layout as the crawl emails.</summary>
    private (string Subject, string Html, string Text) ComposeScheduledRun(Models.Websites.WebsiteRow website)
    {
        var frontend = string.IsNullOrWhiteSpace(_frontendUrl) ? null : _frontendUrl.TrimEnd('/');
        return CrawlReportEmailTemplate.BuildNotice("Scheduled crawl started", website.Name, website.Url,
            "Your scheduled crawl has been queued. You will receive the results by email when it finishes.",
            frontend is null ? null : $"{frontend}/on-page-seo/crawl-discovery?websiteId={website.Id}",
            frontend is null ? null : $"{frontend}/on-page-seo/settings?websiteId={website.Id}",
            _frontendUrl, _supportEmail);
    }

    // ---------------- DG-ON-018: crawl completion report ----------------

    public async Task NotifyCrawlReportAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, CancellationToken ct = default)
    {
        try
        {
            if (!await EmailIncludedAsync(organizationId, ct)) return; // PLAN-FREE-001
            var job = await _jobs.GetAsync(organizationId, crawlJobId, ct);
            var website = await _websites.GetAsync(organizationId, websiteId, ct);
            if (job is null || website is null || job.WebsiteId != websiteId)
            {
                return;
            }

            // Module outcomes are final only once the post-crawl run is Done; the post-crawl worker calls again at that point.
            var postRun = await _postRuns.GetByJobAsync(organizationId, crawlJobId, ct);
            if (postRun is not null && postRun.Stage != PostCrawlStages.Done)
            {
                return;
            }
            if (ResolveReportOutcome(job, postRun) is not { } outcome)
            {
                return; // queued / running / cancelled: nothing to report
            }

            CrawlReportModel? model = null;
            var members = await _organizations.GetMembersAsync(organizationId, ct);
            foreach (var member in members)
            {
                if (outcome == CrawlReportOutcome.Failed && member.Role < AdminRole)
                {
                    continue; // failure reports are operational: administrators only (same rule as AuditFailed)
                }
                var pref = await _repo.GetPreferencesAsync(organizationId, member.UserId, ct);
                if (!WantsReport(job, outcome, pref))
                {
                    continue;
                }

                // Built before the reservation: a build failure must not leave a reserved (Pending) delivery that blocks a later send.
                model ??= await BuildReportAsync(organizationId, website, job, postRun, outcome, ct);

                // One report per (user, crawl job): the unique dedupe key on report_deliveries is the hard guarantee.
                var deliveryId = await _deliveries.TryReserveDeliveryAsync(organizationId, websiteId, member.UserId, ReportDeliveryType.CrawlReport,
                    $"{ReportDeliveryType.CrawlReport}:{crawlJobId}", null, null, ct);
                if (deliveryId is null)
                {
                    continue;
                }
                var (subject, html, text) = CrawlReportEmailTemplate.Build(model, _frontendUrl, _supportEmail);
                await SendAndRecordAsync(deliveryId.Value, member.Email, member.DisplayName, subject, html, text, ct);
            }

            _logger.LogInformation("Crawl report processed for crawl job {JobId} (outcome {Outcome})", crawlJobId, outcome);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Crawl report notification failed for crawl job {JobId}", crawlJobId);
        }
    }

    private async Task<CrawlReportModel> BuildReportAsync(Guid organizationId, Models.Websites.WebsiteRow website, CrawlJobRow job,
        PostCrawlRunRow? postRun, CrawlReportOutcome outcome, CancellationToken ct, LifecycleCountsRow? lifecycle = null)
    {
        // Only this job's own snapshot and lifecycle events; a failed crawl has none, so they are omitted rather than borrowed.
        var failed = outcome == CrawlReportOutcome.Failed;
        var summary = failed ? null : await _repo.GetJobReportSummaryAsync(organizationId, website.Id, job.Id, ct);
        lifecycle = failed ? null : lifecycle ?? await _repo.GetJobLifecycleCountsAsync(organizationId, job.Id, ct);
        // GAP-16: the top issue types of this job's own snapshot (none for a failed crawl).
        var topIssues = failed ? null : TopIssueLines(await _repo.GetJobTopIssuesAsync(organizationId, website.Id, job.Id, TopIssueLimit, ct));
        // The selected modules' own results for this crawl (only when a post-crawl run exists, i.e. modules were selected).
        var moduleResults = postRun is null ? null : await _repo.GetJobModuleResultsAsync(organizationId, job.Id, ct);
        var frontend = string.IsNullOrWhiteSpace(_frontendUrl) ? null : _frontendUrl.TrimEnd('/');
        return new CrawlReportModel(
            website.Name, website.Url, job.Id, job.ScheduleId is not null, outcome, job.StartedAt, job.CompletedAt,
            job.PagesDiscovered,
            job.UrlsFound is { } found && job.UrlsDuplicate is { } dup ? Math.Max(0, found - dup) : null,
            job.PagesCrawled, job.PagesFailed, job.UrlsDuplicate, job.PagesSkippedLimit, job.PageLimit,
            summary,
            ModuleLines(postRun, moduleResults),
            frontend is null ? null : $"{frontend}/on-page-seo/crawl-discovery?websiteId={website.Id}",
            frontend is null ? null : $"{frontend}/on-page-seo/settings?websiteId={website.Id}",
            lifecycle,
            topIssues);
    }

    /// <summary>
    /// GAP-16: display lines for the email's "Top issues" section, in the repository's order (capped at <see cref="TopIssueLimit"/>).
    /// Titles reuse the Fix Center naming; severity uses the snapshot's own buckets (2+ High, 1 Medium, 0 Low) so it matches the chips.
    /// </summary>
    public static IReadOnlyList<CrawlReportTopIssueLine> TopIssueLines(IReadOnlyList<CrawlReportTopIssueRow> rows) =>
        rows.Take(TopIssueLimit)
            .Select(r => new CrawlReportTopIssueLine(FixRuleTitles.Title(r.RuleCode, AccessibilityRuleSet.Empty), SeverityLabel(r.Severity), r.AffectedPages))
            .ToList();

    private static string SeverityLabel(int severity) => severity >= 2 ? "High" : severity == 1 ? "Medium" : "Low";

    /// <summary>
    /// DG-ON-018: the outcome a report describes, from persisted data only. Null for a job that is not final (queued, running) or was
    /// cancelled by the user. Plan limit and configured caps win over partial; a failed post-crawl module makes a crawl partial.
    /// </summary>
    public static CrawlReportOutcome? ResolveReportOutcome(CrawlJobRow job, PostCrawlRunRow? postRun)
    {
        switch ((CrawlJobStatus)job.Status)
        {
            case CrawlJobStatus.Failed:
                return CrawlReportOutcome.Failed;
            case CrawlJobStatus.Completed:
                break;
            default:
                return null;
        }

        if (job.StopReason == nameof(CrawlStopReason.PageLimitReached))
        {
            return CrawlReportOutcome.StoppedAtPlanLimit;
        }
        if (job.StopReason is nameof(CrawlStopReason.TimeLimit) or nameof(CrawlStopReason.ConfiguredLimitReached))
        {
            return CrawlReportOutcome.Stopped;
        }
        return job.PagesFailed + job.PagesSkipped > 0
               || postRun?.Status is PostCrawlStatuses.CompletedWithErrors or PostCrawlStatuses.Failed
            ? CrawlReportOutcome.Partial
            : CrawlReportOutcome.Completed;
    }

    /// <summary>DG-ON-018: the member opted in to reports for this crawl's trigger type (scheduled vs manual) and has email on.</summary>
    public static bool ReportEnabledFor(CrawlJobRow job, AuditNotificationPreferenceRow p) =>
        p.EmailEnabled && (job.ScheduleId is null ? p.ReportOnManualCompletion : p.ReportOnScheduledCompletion);

    /// <summary>DG-ON-018: trigger-type opt-in plus the existing per-outcome toggle (partial, failed, plan limit).</summary>
    public static bool WantsReport(CrawlJobRow job, CrawlReportOutcome outcome, AuditNotificationPreferenceRow p) =>
        ReportEnabledFor(job, p) && outcome switch
        {
            CrawlReportOutcome.Partial => p.AuditPartial,
            CrawlReportOutcome.Failed => p.AuditFailed,
            CrawlReportOutcome.StoppedAtPlanLimit => p.CrawlLimitReached,
            _ => true
        };

    /// <summary>
    /// DG-ON-018: every module selected for this crawl with what actually happened. A started module shows its own run's persisted status
    /// and results (<paramref name="results"/>); one that declined shows the reason; one with no recorded outcome is "Not run". A module is
    /// only "Completed" when its own run says so.
    /// </summary>
    public static IReadOnlyList<CrawlReportModuleLine> ModuleLines(PostCrawlRunRow? postRun, IReadOnlyList<CrawlModuleResultRow>? results = null)
    {
        var runs = (results ?? Array.Empty<CrawlModuleResultRow>()).GroupBy(r => r.Module, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.Ordinal);
        return PostCrawlOutcomes.StartOutcomes(postRun).Select(x =>
        {
            var name = PostCrawlModules.Registry.FirstOrDefault(d => d.Code == x.Code)?.Name ?? x.Code;
            switch (x.Outcome?.Outcome)
            {
                case PostCrawlModuleOutcome.Skipped:
                    return new CrawlReportModuleLine(name, CrawlReportModuleLine.Skipped, x.Outcome!.Message);
                case PostCrawlModuleOutcome.Failed:
                    return new CrawlReportModuleLine(name, CrawlReportModuleLine.Failed, "The analysis could not be started.");
                case PostCrawlModuleOutcome.Started:
                    if (!runs.TryGetValue(x.Code, out var run))
                    {
                        return new CrawlReportModuleLine(name, CrawlReportModuleLine.Started, "Results will be available in SpocOrbit.");
                    }
                    var status = RunStatus(run.Status);
                    return new CrawlReportModuleLine(name, status,
                        status is CrawlReportModuleLine.Completed or CrawlReportModuleLine.CompletedWithErrors ? ModuleDetail(run) : null);
                default:
                    return new CrawlReportModuleLine(name, CrawlReportModuleLine.NotRun);
            }
        }).ToList();
    }

    /// <summary>DG-ON-018: maps a module run's persisted status onto the email's wording (never upgrades a run to completed).</summary>
    private static string RunStatus(string status) => status switch
    {
        "Completed" => CrawlReportModuleLine.Completed,
        "CompletedWithErrors" or "Partial" => CrawlReportModuleLine.CompletedWithErrors,
        "Failed" or "Cancelled" => CrawlReportModuleLine.Failed,
        "Pending" or "Queued" or "Running" or "Processing" => CrawlReportModuleLine.Processing,
        _ => status
    };

    /// <summary>DG-ON-018: a one-line, module-specific summary of a finished run, from its own persisted counters only.</summary>
    public static string? ModuleDetail(CrawlModuleResultRow r)
    {
        static string N(int v) => v.ToString("N0", System.Globalization.CultureInfo.InvariantCulture);
        var parts = new List<string>();
        switch (r.Module)
        {
            case PostCrawlModules.TechnicalSeo:
                if (r.PagesAnalyzed is { } tp) parts.Add($"{N(tp)} pages analysed");
                if (r.Extra1 is { } errors && r.Extra2 is { } warnings) parts.Add($"{N(errors)} errors, {N(warnings)} warnings");
                if (r.Score is { } score) parts.Add($"Indexability score {score.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture)}");
                break;
            case PostCrawlModules.Metadata:
                if (r.PagesAnalyzed is { } mp) parts.Add($"{N(mp)} pages analysed");
                if (r.Extra1 is { } meta && r.Extra2 is { } heads) parts.Add($"{N(meta)} metadata issues, {N(heads)} heading issues");
                break;
            case PostCrawlModules.LinksImages:
                if (r.Extra1 is { } links && r.Extra2 is { } images) parts.Add($"{N(links)} links and {N(images)} images checked");
                if (r.Issues is { } li) parts.Add($"{N(li)} issues");
                break;
            case PostCrawlModules.Sitemaps:
                if (r.Extra1 is { } maps) parts.Add($"{N(maps)} sitemaps checked");
                if (r.Issues is { } si) parts.Add($"{N(si)} issues");
                break;
            case PostCrawlModules.StructuredData:
                if (r.PagesAnalyzed is { } sp) parts.Add($"{N(sp)} pages processed");
                if (r.Extra1 is { } entities) parts.Add($"{N(entities)} schema entities");
                if (r.Issues is { } di) parts.Add($"{N(di)} issues");
                break;
            case PostCrawlModules.PagePerformance:
                if (r.PagesAnalyzed is { } done) parts.Add($"{N(done)} pages measured" + (r.Extra1 is > 0 ? $", {N(r.Extra1.Value)} failed" : string.Empty));
                if (r.Issues is { } pi) parts.Add($"{N(pi)} performance issues");
                break;
            case PostCrawlModules.Recommendations:
                if (r.Issues is { } total) parts.Add($"{N(total)} recommendations" + (r.Extra1 is > 0 ? $" ({N(r.Extra1.Value)} high priority)" : string.Empty));
                break;
            default:
                if (r.PagesAnalyzed is { } p) parts.Add($"{N(p)} pages analysed");
                if (r.Issues is { } i) parts.Add($"{N(i)} issues");
                break;
        }
        return parts.Count == 0 ? null : string.Join(" · ", parts);
    }

    public async Task<int> RetryFailedDeliveriesAsync(int maxAttempts, TimeSpan minWait, int batchSize, CancellationToken ct = default)
    {
        var due = await _repo.ListRetryableAsync(maxAttempts, _clock.UtcNow - minWait, batchSize, ct);
        var attempted = 0;
        foreach (var d in due)
        {
            ct.ThrowIfCancellationRequested();
            try
            {
                if (!await _repo.TryBeginRetryAsync(d.Id, d.AttemptCount, ct))
                {
                    continue; // another worker took it
                }
                attempted++;

                if (!Enum.TryParse<ReportDeliveryType>(d.ReportType, out var ev) || !Guid.TryParse(d.DedupKey.Split(':').Last(), out var jobId))
                {
                    await _deliveries.MarkFailedAsync(d.Id, "Delivery cannot be re-created.", ct);
                    continue;
                }

                // PLAN-FREE-001: a pending retry is not sent after the organization moved to a plan without notification emails.
                if (!await _entitlements.IsFeatureEnabledAsync(d.OrganizationId, FeatureCodes.EmailNotifications, ct))
                {
                    await _deliveries.MarkFailedAsync(d.Id, "Notification emails are not included in the organization's plan.", ct);
                    continue;
                }

                var pref = await _repo.GetPreferencesAsync(d.OrganizationId, d.UserId, ct);
                var job = await _jobs.GetAsync(d.OrganizationId, jobId, ct);
                var website = await _websites.GetAsync(d.OrganizationId, d.WebsiteId, ct);

                // DG-ON-018: a crawl report is rebuilt from the persisted job and post-crawl run, with the member's current preferences.
                if (ev == ReportDeliveryType.CrawlReport)
                {
                    var postRun = job is null ? null : await _postRuns.GetByJobAsync(d.OrganizationId, jobId, ct);
                    var outcome = job is null ? null : ResolveReportOutcome(job, postRun);
                    if (job is null || website is null || outcome is null || !WantsReport(job, outcome.Value, pref))
                    {
                        await _deliveries.MarkFailedAsync(d.Id, "Recipient opted out or the crawl is no longer available.", ct);
                        continue;
                    }
                    var report = await BuildReportAsync(d.OrganizationId, website, job, postRun, outcome.Value, ct);
                    var (rs, rh, rt) = CrawlReportEmailTemplate.Build(report, _frontendUrl, _supportEmail);
                    await SendAndRecordAsync(d.Id, d.Email, d.DisplayName, rs, rh, rt, ct);
                    continue;
                }

                if (!pref.EmailEnabled || !Wants(ev, pref) || job is null || website is null)
                {
                    await _deliveries.MarkFailedAsync(d.Id, "Recipient opted out or the audit is no longer available.", ct);
                    continue;
                }

                // DG-ON-018: rebuilt as the same branded email the first attempt sent (one consolidated email per crawl).
                if (ev == ReportDeliveryType.ScheduledRun)
                {
                    var (ss, sh, st) = ComposeScheduledRun(website);
                    await SendAndRecordAsync(d.Id, d.Email, d.DisplayName, ss, sh, st, ct);
                    continue;
                }
                var run = await _postRuns.GetByJobAsync(d.OrganizationId, jobId, ct);
                if (ResolveReportOutcome(job, run) is not { } crawlOutcome)
                {
                    await _deliveries.MarkFailedAsync(d.Id, "The audit is no longer available.", ct);
                    continue;
                }
                var model = await BuildReportAsync(d.OrganizationId, website, job, run, crawlOutcome, ct);
                var (subject, html, text) = CrawlReportEmailTemplate.Build(model, _frontendUrl, _supportEmail);
                await SendAndRecordAsync(d.Id, d.Email, d.DisplayName, subject, html, text, ct);
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Retrying notification delivery {DeliveryId} failed", d.Id);
            }
        }
        return attempted;
    }

    /// <summary>
    /// PLAN-FREE-001: notification and report emails go through a paid email provider and are a plan feature (Free has none).
    /// In-app notifications are not affected; nothing is reserved or sent when the feature is off.
    /// </summary>
    private async Task<bool> EmailIncludedAsync(Guid organizationId, CancellationToken ct)
    {
        if (await _entitlements.IsFeatureEnabledAsync(organizationId, FeatureCodes.EmailNotifications, ct)) return true;
        _logger.LogInformation("Notification emails skipped for organization {OrganizationId}: not included in the plan", organizationId);
        return false;
    }

    private async Task SendAndRecordAsync(Guid deliveryId, string toEmail, string? toName, string subject, string html, string text, CancellationToken ct)
    {
        var result = await _email.SendAsync(new EmailMessage(toEmail, toName, subject, html, text), ct);
        if (result.Success)
        {
            await _deliveries.MarkDeliveredAsync(deliveryId, result.ProviderMessageId, ct);
        }
        else
        {
            // The failure is stored on the delivery (and retried); the recipient address is never logged.
            await _deliveries.MarkFailedAsync(deliveryId, result.Error ?? "Unknown error", ct);
            _logger.LogWarning("Audit notification delivery {DeliveryId} failed", deliveryId);
        }
    }

    // ---------------- preferences / history ----------------

    public async Task<AuditNotificationPreferencesDto> GetPreferencesAsync(Guid organizationId, Guid userId, CancellationToken ct = default) =>
        ToDto(await _repo.GetPreferencesAsync(organizationId, userId, ct));

    public async Task<AuditNotificationPreferencesDto> UpdatePreferencesAsync(Guid organizationId, Guid userId, AuditNotificationPreferencesDto p, CancellationToken ct = default)
    {
        // DG-ON-018: omitted report toggles (older clients, the audit-preferences endpoint) keep their saved value.
        var saved = p.ReportOnScheduledCompletion is null || p.ReportOnManualCompletion is null
            ? await _repo.GetPreferencesAsync(organizationId, userId, ct)
            : null;
        return ToDto(await _repo.UpsertPreferencesAsync(organizationId, userId, new AuditNotificationPreferenceRow
        {
            EmailEnabled = p.EmailEnabled, InAppEnabled = p.InAppEnabled, AuditCompleted = p.AuditCompleted, AuditPartial = p.AuditPartial,
            AuditFailed = p.AuditFailed, NewIssues = p.NewIssues, ResolvedIssues = p.ResolvedIssues, RegressedIssues = p.RegressedIssues,
            ScheduledRun = p.ScheduledRun, WeeklyReportEnabled = p.WeeklySummary, CrawlLimitReached = p.CrawlLimitReached,
            ReportOnScheduledCompletion = p.ReportOnScheduledCompletion ?? saved!.ReportOnScheduledCompletion,
            ReportOnManualCompletion = p.ReportOnManualCompletion ?? saved!.ReportOnManualCompletion
        }, ct));
    }

    public async Task<PagedResult<AuditNotificationHistoryDto>> ListHistoryAsync(Guid organizationId, Guid? websiteId, string? status, int page, int pageSize, CancellationToken ct = default)
    {
        if (websiteId is { } w)
        {
            _ = await _websites.GetAsync(organizationId, w, ct) ?? throw new NotFoundException("Website", w);
        }

        var rows = await _repo.ListHistoryAsync(organizationId, websiteId, status, page, pageSize, ct);
        return new PagedResult<AuditNotificationHistoryDto>(
            rows.Items.Select(r =>
            {
                var s = (ReportDeliveryStatus)r.Status;
                return new AuditNotificationHistoryDto(r.Id, r.WebsiteId, r.UserId, r.ReportType, s.ToString(), r.AttemptCount, r.Error,
                    s == ReportDeliveryStatus.Failed && r.AttemptCount < MaxDeliveryAttempts, r.SentAt, r.CreatedAt);
            }).ToList(),
            page, pageSize, rows.Total);
    }

    // ---------------- rules ----------------

    /// <summary>Failure and scheduled-run notices are operational: administrators only. Everything else follows the member's own preference.</summary>
    public static bool IsAuthorizedRecipient(ReportDeliveryType ev, int memberRole) =>
        ev is not (ReportDeliveryType.AuditFailed or ReportDeliveryType.ScheduledRun) || memberRole >= AdminRole;

    public static bool Wants(ReportDeliveryType ev, AuditNotificationPreferenceRow p) => ev switch
    {
        ReportDeliveryType.AuditCompleted => p.AuditCompleted,
        ReportDeliveryType.AuditPartial => p.AuditPartial,
        ReportDeliveryType.AuditFailed => p.AuditFailed,
        ReportDeliveryType.NewIssues => p.NewIssues,
        ReportDeliveryType.ResolvedIssues => p.ResolvedIssues,
        ReportDeliveryType.RegressedIssues => p.RegressedIssues,
        ReportDeliveryType.ScheduledRun => p.ScheduledRun,
        ReportDeliveryType.CrawlLimitReached => p.CrawlLimitReached,
        _ => false
    };

    private static AuditNotificationPreferencesDto ToDto(AuditNotificationPreferenceRow r) => new(
        r.EmailEnabled, r.InAppEnabled, r.AuditCompleted, r.AuditPartial, r.AuditFailed, r.NewIssues, r.ResolvedIssues,
        r.RegressedIssues, r.ScheduledRun, r.WeeklyReportEnabled, r.CrawlLimitReached, r.ReportOnScheduledCompletion, r.ReportOnManualCompletion);
}


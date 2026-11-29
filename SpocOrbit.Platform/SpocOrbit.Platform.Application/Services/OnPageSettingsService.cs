using System.Text.Json;
using Microsoft.Extensions.Logging;
using SpocOrbit.Platform.Application.Configuration;
using SpocOrbit.Platform.Application.Crawling;
using SpocOrbit.Platform.Application.Models.AuditNotifications;
using SpocOrbit.Platform.Application.Models.AuditSchedule;
using SpocOrbit.Platform.Application.Models.Crawl;
using SpocOrbit.Platform.Application.Models.Websites;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Application.Ports.Out;
using SpocOrbit.Platform.Application.Scheduling;
using SpocOrbit.Platform.Domain.Abstractions;
using SpocOrbit.Platform.Domain.Constants;
using SpocOrbit.Platform.Domain.Enum;
using SpocOrbit.Platform.Domain.Exceptions;

namespace SpocOrbit.Platform.Application.Services;

/// <summary>
/// DG-ON-017: On-Page SEO Settings. A facade over the existing infrastructure, never a second one:
/// <list type="bullet">
/// <item>scope, modules and execution options live on the website's seo_audit_configurations row (also edited by crawl/configurations);</item>
/// <item>the schedule is the website's single crawl_schedules row, executed by the existing <see cref="CrawlSchedulerService"/>;</item>
/// <item>notifications are the caller's own notification_preferences (sent by <see cref="AuditNotificationService"/>);</item>
/// <item>Run Crawl Now goes through <see cref="CrawlService.CreateJobAsync"/> (verification, overlap, monthly scans, run snapshot).</item>
/// </list>
/// robots.txt is always respected, overlapping jobs are always prevented and the plan page limit is always enforced server-side.
/// </summary>
public sealed class OnPageSettingsService : IOnPageSettingsService
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private readonly IWebsiteRepository _websites;
    private readonly ICrawlConfigurationRepository _configs;
    private readonly IAuditScheduleRepository _schedules;
    private readonly ICrawlSettingsRepository _settings;
    private readonly ICrawlJobRepository _jobs;
    private readonly ICrawlService _crawl;
    private readonly IAuditNotificationService _notifications;
    private readonly IEntitlementService _entitlements;
    private readonly CrawlerOptions _options;
    private readonly IClock _clock;
    private readonly ILogger<OnPageSettingsService> _logger;

    public OnPageSettingsService(IWebsiteRepository websites, ICrawlConfigurationRepository configs, IAuditScheduleRepository schedules,
        ICrawlSettingsRepository settings, ICrawlJobRepository jobs, ICrawlService crawl, IAuditNotificationService notifications,
        IEntitlementService entitlements, CrawlerOptions options, IClock clock, ILogger<OnPageSettingsService> logger)
    {
        _websites = websites;
        _configs = configs;
        _schedules = schedules;
        _settings = settings;
        _jobs = jobs;
        _crawl = crawl;
        _notifications = notifications;
        _entitlements = entitlements;
        _options = options;
        _clock = clock;
        _logger = logger;
    }

    public async Task<OnPageSettingsDto> GetAsync(Guid organizationId, Guid userId, Guid websiteId, CancellationToken ct = default)
    {
        var website = await RequireWebsiteAsync(organizationId, websiteId, ct);
        return await BuildAsync(organizationId, userId, website, ct);
    }

    public async Task<OnPageSettingsDto> SaveAsync(Guid organizationId, Guid userId, Guid websiteId, SaveOnPageSettingsInput input,
        CancellationToken ct = default)
    {
        var website = await RequireWebsiteAsync(organizationId, websiteId, ct);
        if (website.Status == (int)WebsiteStatus.Archived)
        {
            throw new ValidationException(new Dictionary<string, string[]>
            {
                ["websiteId"] = new[] { "An archived website cannot have crawl settings." }
            });
        }

        var config = await _configs.GetByWebsiteAsync(organizationId, websiteId, ct);
        var schedule = await _schedules.GetByWebsiteAsync(organizationId, websiteId, ct);
        var planMax = await PlanLimitLookup.MaxPagesPerWebsiteAsync(_entitlements, organizationId, ct);
        var errors = new Dictionary<string, string[]>();

        // ---- crawl scope ----
        var scope = input.Scope;
        var mode = scope?.SourceMode is null ? CurrentMode(config) : CrawlSourceModes.Find(scope.SourceMode);
        if (mode is null)
        {
            errors["scope.sourceMode"] = new[] { $"Crawl source must be one of: {string.Join(", ", CrawlSourceModes.All)}." };
        }
        if (scope?.RespectRobotsTxt == false)
        {
            errors["scope.respectRobotsTxt"] = new[] { "robots.txt rules are always respected and cannot be turned off." };
        }

        // Unchanged limits are clamped to the current plan first, so a downgraded plan never blocks saving other settings.
        var current = CrawlConfigurationRules.Clamp(CurrentLimits(config, planMax), _options, planMax);
        var limits = current with { MaxPages = scope?.MaxPages ?? current.MaxPages, MaxDepth = scope?.MaxDepth ?? current.MaxDepth };
        foreach (var (key, messages) in CrawlConfigurationRules.ValidateLimits(limits, _options, planMax))
        {
            errors[key.Replace("limits.", "scope.", StringComparison.Ordinal)] = messages;
        }

        var sitemapUrl = scope?.SitemapUrl is null ? config?.SitemapUrl
            : string.IsNullOrWhiteSpace(scope.SitemapUrl) ? null : scope.SitemapUrl.Trim();
        if (sitemapUrl is not null)
        {
            // Same SSRF/scope rules as seed URLs: absolute http(s), no internal host or IP literal, on this website.
            IReadOnlyList<string> urls = Array.Empty<string>();
            if (Uri.TryCreate(website.Url, UriKind.Absolute, out var site))
            {
                var (valid, urlErrors) = CrawlConfigurationRules.ValidateSeedUrls(new[] { sitemapUrl }, site,
                    CrawlConfigurationService.ReadList(config?.AllowedDomainsJson), _options);
                urls = urlErrors.Count == 0 ? valid : Array.Empty<string>();
            }
            if (urls.Count == 0)
            {
                errors["scope.sitemapUrl"] = new[] { "The sitemap URL must be an absolute http(s) URL on this website." };
            }
            else
            {
                sitemapUrl = urls[0];
            }
        }

        var (include, includeErrors) = CrawlConfigurationRules.ValidatePatterns(
            scope?.IncludePatterns ?? CrawlConfigurationService.ReadList(config?.IncludePatternsJson), "scope.includePatterns", _options);
        var (exclude, excludeErrors) = CrawlConfigurationRules.ValidatePatterns(
            scope?.ExcludePatterns ?? CrawlConfigurationService.ReadList(config?.ExcludePatternsJson), "scope.excludePatterns", _options);
        Merge(errors, includeErrors);
        Merge(errors, excludeErrors);

        // ---- auto-run modules (the backend registry is authoritative) ----
        var previousModules = PostCrawlAnalysisService.ResolveModules(config?.PostCrawlModulesJson);
        var modules = previousModules;
        var modulesJson = config?.PostCrawlModulesJson;
        if (input.Modules is { } chosen)
        {
            var invalid = chosen.Where(c => PostCrawlModules.Find(c) is null).ToList();
            if (invalid.Count > 0)
            {
                errors["modules"] = new[]
                {
                    $"Not an auto-run module: {string.Join(", ", invalid)}. Allowed: {string.Join(", ", PostCrawlModules.All)}."
                };
            }
            else
            {
                var set = chosen.Select(PostCrawlModules.Find).ToHashSet();
                modules = PostCrawlModules.All.Where(set.Contains).ToList();
                modulesJson = JsonSerializer.Serialize(modules);
            }
        }

        // ---- execution behaviour ----
        var skipUnchanged = input.Execution?.SkipUnchangedPages ?? config?.SkipUnchangedPages ?? false;
        var retryFailed = input.Execution?.RetryFailedPages ?? config?.RetryFailedPages ?? true;
        var maxRetries = input.Execution?.MaxRetries ?? EffectiveRetries(config);
        Merge(errors, CrawlConfigurationRules.ValidateRetries(maxRetries, _options));

        // ---- schedule (shape) ----
        var frequency = CrawlFrequency.Manual;
        var timezone = schedule?.Timezone ?? OnPageSettingsDefaults.Timezone;
        var time = TimeSpan.Zero;
        int? dayOfWeek = null;
        int? dayOfMonth = null;
        if (input.Schedule is { } s)
        {
            if (!Enum.TryParse(s.Frequency?.Trim() ?? string.Empty, ignoreCase: true, out frequency)
                || !AuditScheduleRules.Frequencies.Contains(frequency.ToString()))
            {
                errors["schedule.frequency"] = new[] { "Frequency must be Daily, Weekly or Monthly." };
            }
            if (!string.IsNullOrWhiteSpace(s.Timezone))
            {
                timezone = s.Timezone.Trim();
            }
            if (!ScheduleCalculator.TryResolveTimeZone(timezone, out _))
            {
                errors["schedule.timezone"] = new[] { "Unknown timezone." };
            }
            if (!ScheduleCalculator.TryParseTimeOfDay(s.TimeOfDay, out time))
            {
                errors["schedule.timeOfDay"] = new[] { "Time is required in HH:mm (24-hour) format." };
            }
            if (frequency == CrawlFrequency.Weekly)
            {
                if (s.DayOfWeek is not (>= 0 and <= 6))
                {
                    errors["schedule.dayOfWeek"] = new[] { "Day of week is required for weekly crawls (0 = Sunday ... 6 = Saturday)." };
                }
                else
                {
                    dayOfWeek = s.DayOfWeek;
                }
            }
            // GAP-30: Monthly needs its day of month; other frequencies store none.
            if (frequency == CrawlFrequency.Monthly)
            {
                if (s.DayOfMonth is not (>= 1 and <= ScheduleCalculator.MaxDayOfMonth))
                {
                    errors["schedule.dayOfMonth"] = new[] { $"Day of month is required for monthly crawls (1 ... {ScheduleCalculator.MaxDayOfMonth})." };
                }
                else
                {
                    dayOfMonth = s.DayOfMonth;
                }
            }
        }

        if (errors.Count > 0)
        {
            throw new ValidationException(errors);
        }

        // ---- plan entitlements (402) ----
        // GAP-09: only an enabled Daily schedule needs the plan feature, so a Daily schedule can always be turned off (the scheduler
        // re-checks the plan before every run anyway).
        if (input.Schedule is { Enabled: true } && frequency == CrawlFrequency.Daily
            && !await _entitlements.IsFeatureEnabledAsync(organizationId, FeatureCodes.CrawlFrequencyDaily, ct))
        {
            throw new EntitlementException(FeatureCodes.CrawlFrequencyDaily, null, 0,
                "Daily crawls are not included in your plan. Choose a weekly schedule or upgrade.");
        }
        foreach (var added in modules.Except(previousModules))
        {
            var descriptor = PostCrawlModules.Registry.First(d => d.Code == added);
            if (descriptor.FeatureCode is { } feature && !await _entitlements.IsFeatureEnabledAsync(organizationId, feature, ct))
            {
                throw new EntitlementException(feature, null, 0, $"{descriptor.Name} is not included in your plan.");
            }
        }

        // ---- persist (configuration + schedule + history in one transaction) ----
        CrawlScheduleSettingsSave? scheduleSave = null;
        string? scheduleEvent = null;
        if (input.Schedule is { } sched)
        {
            var next = sched.Enabled ? ScheduleCalculator.NextRun(frequency, timezone, dayOfWeek, time, _clock.UtcNow, dayOfMonth: dayOfMonth) : null;
            scheduleSave = new CrawlScheduleSettingsSave(schedule?.Id ?? Guid.NewGuid(), (int)frequency, sched.Enabled, timezone, dayOfWeek, time, next,
                dayOfMonth);
            var wasEnabled = IsScheduleActive(schedule);
            if (wasEnabled != sched.Enabled)
            {
                scheduleEvent = sched.Enabled ? CrawlSettingsEventTypes.ScheduleEnabled : CrawlSettingsEventTypes.ScheduleDisabled;
            }
        }

        // A changed source maps onto the existing discovery flags; an unchanged source keeps the saved flags.
        // GAP-09: a first save that does not choose a source (e.g. a schedule-only save) keeps the crawler's no-configuration
        // discovery (homepage + sitemap), so saving a schedule never changes what the crawl discovers.
        var keepDefaultDiscovery = config is null && scope?.SourceMode is null;
        var sourceChanged = config is null || scope?.SourceMode is not null;
        var discoverHomepage = keepDefaultDiscovery || (sourceChanged ? mode != CrawlSourceModes.XmlSitemap : config!.DiscoverHomepage);
        var discoverSitemap = keepDefaultDiscovery || (sourceChanged ? mode == CrawlSourceModes.XmlSitemap : config!.DiscoverSitemap);

        var save = new CrawlSettingsSave(
            organizationId, websiteId, config?.Id ?? Guid.NewGuid(), userId,
            CrawlConfigurationRules.Defaults(_options, planMax), config?.RuleSetVersion ?? _options.RuleSetVersion,
            limits.MaxPages, limits.MaxDepth, discoverHomepage, discoverSitemap, mode!, sitemapUrl,
            JsonSerializer.Serialize(include), JsonSerializer.Serialize(exclude), modulesJson,
            skipUnchanged, retryFailed, maxRetries, scheduleSave,
            config is null && schedule is null ? null : Describe(config, schedule, planMax),
            Describe(mode!, sitemapUrl, limits.MaxPages, limits.MaxDepth, include, exclude, modules, skipUnchanged, retryFailed, maxRetries,
                scheduleSave is null ? DescribeSchedule(schedule) : new ScheduleAudit(scheduleSave.Enabled,
                    ((CrawlFrequency)scheduleSave.Frequency).ToString(), scheduleSave.DayOfWeek, scheduleSave.TimeOfDay.ToString(@"hh\:mm"),
                    scheduleSave.Timezone, scheduleSave.DayOfMonth)),
            scheduleEvent);
        await _settings.SaveAsync(save, ct);

        // Notification choices belong to the caller (per-member preferences), so they are saved outside the settings transaction.
        if (input.Notifications is { } n)
        {
            var prefs = await _notifications.GetPreferencesAsync(organizationId, userId, ct);
            await _notifications.UpdatePreferencesAsync(organizationId, userId, prefs with
            {
                AuditCompleted = n.CrawlCompleted ?? prefs.AuditCompleted,
                AuditFailed = n.CrawlFailed ?? prefs.AuditFailed,
                CrawlLimitReached = n.LimitReached ?? prefs.CrawlLimitReached,
                // DG-ON-018: crawl completion report preferences (omitted = keep saved value)
                AuditPartial = n.CrawlPartial ?? prefs.AuditPartial,
                ReportOnScheduledCompletion = n.ReportOnScheduledCompletion ?? prefs.ReportOnScheduledCompletion,
                ReportOnManualCompletion = n.ReportOnManualCompletion ?? prefs.ReportOnManualCompletion
            }, ct);
        }

        _logger.LogInformation(
            "Crawl settings saved for website {WebsiteId} by user {UserId}: schedule enabled {ScheduleEnabled}, {ModuleCount} auto-run module(s)",
            websiteId, userId, scheduleSave?.Enabled ?? IsScheduleActive(schedule), modules.Count);

        return await BuildAsync(organizationId, userId, website, ct);
    }

    public async Task<OnPageScheduleSettingsDto> SaveScheduleAsync(Guid organizationId, Guid userId, Guid websiteId,
        OnPageScheduleInput schedule, CancellationToken ct = default) =>
        (await SaveAsync(organizationId, userId, websiteId, new SaveOnPageSettingsInput(schedule, null, null, null, null), ct)).Schedule;

    public async Task<OnPageScheduleSettingsDto> SaveLegacyFrequencyAsync(Guid organizationId, Guid userId, Guid websiteId, string? frequency,
        CancellationToken ct = default)
    {
        if (!Enum.TryParse<CrawlFrequency>((frequency ?? string.Empty).Trim(), ignoreCase: true, out var requested)
            || !Enum.IsDefined(requested))
        {
            throw new ValidationException(new Dictionary<string, string[]>
            {
                ["frequency"] = new[] { "Frequency must be Manual, Daily, Weekly or Monthly." }
            });
        }

        _ = await RequireWebsiteAsync(organizationId, websiteId, ct);
        var existing = await _schedules.GetByWebsiteAsync(organizationId, websiteId, ct);
        var saved = existing is null || existing.Status == AuditScheduleRules.Archived ? null : existing;

        // Manual = off, keeping what is saved; Daily/Weekly/Monthly (GAP-30) = on with that frequency. Day, time and timezone are kept (or defaulted).
        var savedFrequency = saved is not null && (CrawlFrequency)saved.Frequency is CrawlFrequency.Daily or CrawlFrequency.Weekly or CrawlFrequency.Monthly
            ? (CrawlFrequency)saved.Frequency
            : CrawlFrequency.Weekly;
        var target = requested == CrawlFrequency.Manual ? savedFrequency : requested;
        int? dayOfWeek = target == CrawlFrequency.Weekly ? saved?.DayOfWeek ?? OnPageSettingsDefaults.DayOfWeek : null;
        int? dayOfMonth = target == CrawlFrequency.Monthly ? saved?.DayOfMonth ?? OnPageSettingsDefaults.DayOfMonth : null;
        var time = saved?.TimeOfDay?.ToString(@"hh\:mm") ?? OnPageSettingsDefaults.TimeOfDay;
        var timezone = string.IsNullOrWhiteSpace(saved?.Timezone) ? OnPageSettingsDefaults.Timezone : saved.Timezone;

        return await SaveScheduleAsync(organizationId, userId, websiteId,
            new OnPageScheduleInput(requested != CrawlFrequency.Manual, target.ToString(), dayOfWeek, time, timezone, dayOfMonth), ct);
    }

    public async Task<RunCrawlNowDto> RunNowAsync(Guid organizationId, Guid userId, Guid websiteId, CancellationToken ct = default)
    {
        _ = await RequireWebsiteAsync(organizationId, websiteId, ct);

        // Same pipeline as every other crawl: verification, one active job per website, monthly scans, saved settings snapshot.
        var active = await _jobs.GetActiveByWebsiteAsync(websiteId, ct);
        var job = await _crawl.CreateJobAsync(organizationId, websiteId, new CreateCrawlJobInput(null), ct);
        var alreadyRunning = active is not null && active.Id == job.Id;

        if (!alreadyRunning)
        {
            try
            {
                await _settings.AddEventAsync(organizationId, websiteId, CrawlSettingsEventTypes.RunNowRequested, job.Id, userId, null, ct);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                // The job is already queued; a missing history row must not turn that into an error for the user.
                _logger.LogWarning(ex, "Run Crawl Now: history could not be recorded for crawl job {JobId}", job.Id);
            }
            _logger.LogInformation("Run Crawl Now queued crawl job {JobId} for website {WebsiteId}", job.Id, websiteId);
        }

        return new RunCrawlNowDto(job.Id, job.Status, alreadyRunning);
    }

    // ---------------- read model ----------------

    private async Task<OnPageSettingsDto> BuildAsync(Guid organizationId, Guid userId, WebsiteRow website, CancellationToken ct)
    {
        var config = await _configs.GetByWebsiteAsync(organizationId, website.Id, ct);
        var schedule = await _schedules.GetByWebsiteAsync(organizationId, website.Id, ct);
        var planMax = await PlanLimitLookup.MaxPagesPerWebsiteAsync(_entitlements, organizationId, ct);
        var prefs = await _notifications.GetPreferencesAsync(organizationId, userId, ct);
        var dailyAllowed = await _entitlements.IsFeatureEnabledAsync(organizationId, FeatureCodes.CrawlFrequencyDaily, ct);
        var selected = PostCrawlAnalysisService.ResolveModules(config?.PostCrawlModulesJson);

        var modules = new List<AutoRunModuleDto>();
        foreach (var m in PostCrawlModules.Registry)
        {
            var entitled = m.FeatureCode is null || await _entitlements.IsFeatureEnabledAsync(organizationId, m.FeatureCode, ct);
            var reason = m.UnavailableReason ?? (entitled ? null : "Not included in your plan.");
            modules.Add(new AutoRunModuleDto(m.Code, m.Name, m.Description, m.Order, m.Selectable,
                m.AlwaysOn || selected.Contains(m.Code), m.AlwaysOn, m.Selectable && entitled, entitled, m.RequiresPageFacts,
                m.DependsOn, m.FeatureCode, m.DefaultEnabled, reason));
        }

        var limits = CrawlConfigurationRules.Clamp(CurrentLimits(config, planMax), _options, planMax);
        return new OnPageSettingsDto(
            website.Id,
            config is not null,
            ToScheduleDto(schedule),
            modules,
            new CrawlScopeSettingsDto(CurrentMode(config), website.Url, config?.SitemapUrl, limits.MaxPages, limits.MaxDepth,
                CrawlConfigurationService.ReadList(config?.IncludePatternsJson), CrawlConfigurationService.ReadList(config?.ExcludePatternsJson),
                RespectRobotsTxt: true),
            new CrawlExecutionSettingsDto(config?.SkipUnchangedPages ?? false, AvoidOverlappingJobs: true, config?.RetryFailedPages ?? true,
                EffectiveRetries(config), StopAtPlanLimit: true),
            new CrawlSettingsLimitsDto(planMax, _options.ServerMaxPages, _options.ServerMaxDepth, _options.ServerMaxRetries,
                _options.MaxUrlPatterns, dailyAllowed),
            new CrawlNotificationSettingsDto(prefs.AuditCompleted, prefs.AuditFailed, prefs.CrawlLimitReached,
                prefs.AuditPartial, prefs.ReportOnScheduledCompletion ?? false, prefs.ReportOnManualCompletion ?? false));
    }

    private static OnPageScheduleSettingsDto ToScheduleDto(AuditScheduleRow? s)
    {
        if (s is null || s.Status == AuditScheduleRules.Archived)
        {
            return new OnPageScheduleSettingsDto(false, OnPageSettingsDefaults.Frequency, OnPageSettingsDefaults.DayOfWeek,
                OnPageSettingsDefaults.TimeOfDay, OnPageSettingsDefaults.Timezone, null, s?.LastRunAt, s?.LastRunStatus);
        }

        // Legacy rows (PUT crawl/schedule before GAP-09) could be Manual or have no time of day. GAP-09 stops writing them and V093
        // normalizes existing ones, so these fallbacks are defensive only.
        var frequency = (CrawlFrequency)s.Frequency is CrawlFrequency.Daily or CrawlFrequency.Weekly or CrawlFrequency.Monthly // GAP-30
            ? ((CrawlFrequency)s.Frequency).ToString()
            : OnPageSettingsDefaults.Frequency;
        var enabled = IsScheduleActive(s);
        return new OnPageScheduleSettingsDto(
            enabled,
            frequency,
            s.DayOfWeek ?? (frequency == OnPageSettingsDefaults.Frequency ? OnPageSettingsDefaults.DayOfWeek : null),
            s.TimeOfDay?.ToString(@"hh\:mm") ?? OnPageSettingsDefaults.TimeOfDay,
            string.IsNullOrWhiteSpace(s.Timezone) ? OnPageSettingsDefaults.Timezone : s.Timezone,
            enabled ? s.NextRunAt : null,
            s.LastRunAt,
            s.LastRunStatus,
            frequency == nameof(CrawlFrequency.Monthly) ? s.DayOfMonth ?? OnPageSettingsDefaults.DayOfMonth : null);
    }

    // ---------------- helpers ----------------

    private async Task<WebsiteRow> RequireWebsiteAsync(Guid organizationId, Guid websiteId, CancellationToken ct) =>
        await _websites.GetAsync(organizationId, websiteId, ct) ?? throw new NotFoundException("Website", websiteId);

    private static bool IsScheduleActive(AuditScheduleRow? s) => s is { Enabled: true, Status: AuditScheduleRules.Active };

    private static string CurrentMode(CrawlConfigurationRow? c) =>
        CrawlSourceModes.Derive(c?.CrawlSourceMode, c?.DiscoverHomepage ?? true, c?.DiscoverSitemap ?? true);

    private CrawlLimitsDto CurrentLimits(CrawlConfigurationRow? c, long? planMax) => c is null
        ? CrawlConfigurationRules.Defaults(_options, planMax)
        : new CrawlLimitsDto(c.MaxPages, c.MaxDepth, c.TimeLimitSeconds, c.MaxPageSizeBytes, c.MaxConcurrency, c.RequestsPerHostSecond);

    private int EffectiveRetries(CrawlConfigurationRow? c) =>
        Math.Clamp(c?.MaxPageRetries ?? _options.MaxRetries, 0, _options.ServerMaxRetries);

    private static void Merge(Dictionary<string, string[]> target, Dictionary<string, string[]> source)
    {
        foreach (var (key, value) in source)
        {
            target[key] = value;
        }
    }

    // ---------------- change history (crawl_settings_events previous/new JSON) ----------------

    private sealed record ScheduleAudit(bool Enabled, string Frequency, int? DayOfWeek, string? TimeOfDay, string Timezone, int? DayOfMonth = null);

    private sealed record SettingsAudit(
        string SourceMode, string? SitemapUrl, int MaxPages, int MaxDepth, IReadOnlyList<string> IncludePatterns,
        IReadOnlyList<string> ExcludePatterns, IReadOnlyList<string> Modules, bool SkipUnchangedPages, bool RetryFailedPages,
        int MaxRetries, ScheduleAudit? Schedule);

    private string Describe(CrawlConfigurationRow? c, AuditScheduleRow? s, long? planMax)
    {
        var limits = CurrentLimits(c, planMax);
        return Describe(CurrentMode(c), c?.SitemapUrl, limits.MaxPages, limits.MaxDepth,
            CrawlConfigurationService.ReadList(c?.IncludePatternsJson), CrawlConfigurationService.ReadList(c?.ExcludePatternsJson),
            PostCrawlAnalysisService.ResolveModules(c?.PostCrawlModulesJson), c?.SkipUnchangedPages ?? false, c?.RetryFailedPages ?? true,
            EffectiveRetries(c), DescribeSchedule(s));
    }

    private static string Describe(string mode, string? sitemapUrl, int maxPages, int maxDepth, IReadOnlyList<string> include,
        IReadOnlyList<string> exclude, IReadOnlyList<string> modules, bool skipUnchanged, bool retryFailed, int maxRetries, ScheduleAudit? schedule) =>
        JsonSerializer.Serialize(new SettingsAudit(mode, sitemapUrl, maxPages, maxDepth, include, exclude, modules, skipUnchanged, retryFailed,
            maxRetries, schedule), Json);

    private static ScheduleAudit? DescribeSchedule(AuditScheduleRow? s) => s is null
        ? null
        : new ScheduleAudit(IsScheduleActive(s), ((CrawlFrequency)s.Frequency).ToString(), s.DayOfWeek, s.TimeOfDay?.ToString(@"hh\:mm"), s.Timezone,
            s.DayOfMonth);
}

using System.Text.Json;
using Microsoft.Extensions.Logging;
using SpocOrbit.Platform.Application.Configuration;
using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Crawling;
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
/// DG-ON-013 F2.1/F2.3: recurring audit schedules. Reuses crawl_schedules and the existing scheduler/worker (one schedule per website);
/// this service only validates and stores the configuration and computes the timezone-aware next run. Executing schedules stays with
/// <see cref="CrawlSchedulerService"/>.
/// <para>
/// GAP-09: the write operations (create, update, status, archive) are deprecated for UI use (PUT crawl-settings is the single UI path)
/// but keep working on the same crawl_schedules row with the same rules, and every change is also written to the crawl_settings_events
/// history so the Settings page history shows it.
/// </para>
/// </summary>
public sealed class AuditScheduleService : IAuditScheduleService
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private readonly IAuditScheduleRepository _schedules;
    private readonly IWebsiteRepository _websites;
    private readonly ICrawlConfigurationRepository _configs;
    private readonly IEntitlementService _entitlements;
    private readonly CrawlerOptions _options;
    private readonly IClock _clock;
    private readonly ICrawlSettingsRepository _history;
    private readonly ILogger<AuditScheduleService> _logger;

    public AuditScheduleService(IAuditScheduleRepository schedules, IWebsiteRepository websites, ICrawlConfigurationRepository configs,
        IEntitlementService entitlements, CrawlerOptions options, IClock clock, ICrawlSettingsRepository history,
        ILogger<AuditScheduleService> logger)
    {
        _schedules = schedules;
        _websites = websites;
        _configs = configs;
        _entitlements = entitlements;
        _options = options;
        _clock = clock;
        _history = history;
        _logger = logger;
    }

    public async Task<PagedResult<AuditScheduleDto>> ListAsync(Guid organizationId, Guid? websiteId, string? status, int page, int pageSize, CancellationToken ct = default)
    {
        if (websiteId is { } w)
        {
            _ = await _websites.GetAsync(organizationId, w, ct) ?? throw new NotFoundException("Website", w);
        }

        var rows = await _schedules.ListAsync(organizationId, websiteId, NormalizeStatus(status), page, pageSize, ct);
        var planMax = await PlanLimitLookup.MaxPagesPerWebsiteAsync(_entitlements, organizationId, ct);
        return new PagedResult<AuditScheduleDto>(rows.Items.Select(r => ToDto(r, planMax, null)).ToList(), page, pageSize, rows.Total);
    }

    public async Task<AuditScheduleDto> GetAsync(Guid organizationId, Guid? websiteId, Guid scheduleId, CancellationToken ct = default)
    {
        var row = await RequireAsync(organizationId, websiteId, scheduleId, ct);
        return await ToDetailAsync(organizationId, row, ct);
    }

    public async Task<AuditScheduleDto> CreateAsync(Guid organizationId, Guid userId, Guid websiteId, AuditScheduleInput input, CancellationToken ct = default)
    {
        var website = await RequireWebsiteAsync(organizationId, websiteId, ct);
        var save = await BuildAsync(organizationId, website, Guid.NewGuid(), input, userId, ct);

        var existing = await _schedules.GetByWebsiteAsync(organizationId, websiteId, ct);
        if (existing is not null && existing.Status != AuditScheduleRules.Archived)
        {
            throw new ConflictException("This website already has an audit schedule; update it instead.");
        }

        var saved = await _schedules.UpsertAsync(save with { Id = existing?.Id ?? save.Id }, ct);
        if (existing is not null)
        {
            // Re-creating over an archived schedule reactivates it.
            await _schedules.SetStatusAsync(organizationId, saved.Id, AuditScheduleRules.Active, true, save.NextRunAt, ct);
            saved = (await _schedules.GetAsync(organizationId, saved.Id, ct))!;
        }
        await RecordHistoryAsync(organizationId, userId, saved, CrawlSettingsEventTypes.SettingsUpdated, ct);
        await RecordHistoryAsync(organizationId, userId, saved, CrawlSettingsEventTypes.ScheduleEnabled, ct);
        return await ToDetailAsync(organizationId, saved, ct);
    }

    public async Task<AuditScheduleDto> UpdateAsync(Guid organizationId, Guid userId, Guid websiteId, Guid scheduleId, AuditScheduleInput input, CancellationToken ct = default)
    {
        var existing = await RequireAsync(organizationId, websiteId, scheduleId, ct);
        if (existing.Status == AuditScheduleRules.Archived)
        {
            throw new ConflictException("An archived schedule cannot be changed.");
        }

        var website = await RequireWebsiteAsync(organizationId, websiteId, ct);
        var save = await BuildAsync(organizationId, website, existing.Id, input, existing.CreatedBy, ct);
        var saved = await _schedules.UpsertAsync(save, ct);
        await RecordHistoryAsync(organizationId, userId, saved, CrawlSettingsEventTypes.SettingsUpdated, ct);
        return await ToDetailAsync(organizationId, saved, ct);
    }

    public async Task<AuditScheduleDto> SetStatusAsync(Guid organizationId, Guid userId, Guid websiteId, Guid scheduleId, string status, CancellationToken ct = default)
    {
        if (!AuditScheduleRules.SettableStatuses.Contains(status, StringComparer.OrdinalIgnoreCase))
        {
            throw Invalid("status", "Status must be Active or Disabled.");
        }

        var existing = await RequireAsync(organizationId, websiteId, scheduleId, ct);
        if (existing.Status == AuditScheduleRules.Archived)
        {
            throw new ConflictException("An archived schedule cannot be enabled or disabled.");
        }

        var enable = status.Equals(AuditScheduleRules.Active, StringComparison.OrdinalIgnoreCase);
        DateTimeOffset? next = existing.NextRunAt;
        if (enable)
        {
            var frequency = (CrawlFrequency)existing.Frequency;
            await EnsureFrequencyAllowedAsync(organizationId, frequency, ct);
            next = ScheduleCalculator.NextRun(frequency, existing.Timezone, existing.DayOfWeek, existing.TimeOfDay, _clock.UtcNow, existing.NextRunAt,
                existing.DayOfMonth);
        }

        await _schedules.SetStatusAsync(organizationId, scheduleId, enable ? AuditScheduleRules.Active : AuditScheduleRules.Disabled, enable, next, ct);
        var updated = (await _schedules.GetAsync(organizationId, scheduleId, ct))!;
        await RecordHistoryAsync(organizationId, userId, updated,
            enable ? CrawlSettingsEventTypes.ScheduleEnabled : CrawlSettingsEventTypes.ScheduleDisabled, ct);
        return await ToDetailAsync(organizationId, updated, ct);
    }

    public async Task ArchiveAsync(Guid organizationId, Guid userId, Guid websiteId, Guid scheduleId, CancellationToken ct = default)
    {
        var existing = await RequireAsync(organizationId, websiteId, scheduleId, ct);
        await _schedules.SetStatusAsync(organizationId, scheduleId, AuditScheduleRules.Archived, false, null, ct);
        existing.Enabled = false;
        existing.Status = AuditScheduleRules.Archived;
        await RecordHistoryAsync(organizationId, userId, existing, CrawlSettingsEventTypes.ScheduleDisabled, ct);
    }

    public async Task<PagedResult<AuditScheduleExecutionDto>> ListExecutionsAsync(Guid organizationId, Guid websiteId, Guid scheduleId, int page, int pageSize, CancellationToken ct = default)
    {
        _ = await RequireAsync(organizationId, websiteId, scheduleId, ct);
        var rows = await _schedules.ListExecutionsAsync(organizationId, scheduleId, page, pageSize, ct);
        return new PagedResult<AuditScheduleExecutionDto>(
            rows.Items.Select(r => new AuditScheduleExecutionDto(r.JobId, ((CrawlJobStatus)r.Status).ToString(), r.RequestedAt, r.StartedAt,
                r.CompletedAt, r.PagesCrawled, r.Error, r.SnapshotId)).ToList(),
            page, pageSize, rows.Total);
    }

    // ---------------- GAP-09: shared change history ----------------

    /// <summary>
    /// Appends the change to crawl_settings_events (the Settings page history). The schedule is already saved, so a failed history
    /// write is logged and never turned into an error (no unit of work spans both writes).
    /// </summary>
    private async Task RecordHistoryAsync(Guid organizationId, Guid userId, AuditScheduleRow row, string eventType, CancellationToken ct)
    {
        try
        {
            var json = JsonSerializer.Serialize(new
            {
                Enabled = row.Enabled && row.Status == AuditScheduleRules.Active,
                Frequency = ((CrawlFrequency)row.Frequency).ToString(),
                row.DayOfWeek,
                row.DayOfMonth, // GAP-30
                TimeOfDay = row.TimeOfDay?.ToString(@"hh\:mm"),
                row.Timezone
            }, Json);
            await _history.AddEventAsync(organizationId, row.WebsiteId, eventType, null, userId, json, ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogWarning(ex, "Audit schedule {ScheduleId}: history event {EventType} could not be recorded", row.Id, eventType);
        }
    }

    // ---------------- validation and mapping ----------------

    /// <summary>Validates the input, enforces the plan and computes the next run.</summary>
    private async Task<AuditScheduleSave> BuildAsync(Guid organizationId, WebsiteRow website, Guid id, AuditScheduleInput input, Guid? createdBy, CancellationToken ct)
    {
        var errors = new Dictionary<string, string[]>();

        if (!Enum.TryParse<CrawlFrequency>((input.Frequency ?? "").Trim(), ignoreCase: true, out var frequency)
            || !AuditScheduleRules.Frequencies.Contains(frequency.ToString()))
        {
            errors["frequency"] = new[] { "Frequency must be Daily, Weekly or Monthly." };
        }

        if (input.Name is { Length: > AuditScheduleRules.MaxNameLength })
        {
            errors["name"] = new[] { $"The name can be at most {AuditScheduleRules.MaxNameLength} characters." };
        }

        var timezone = string.IsNullOrWhiteSpace(input.Timezone) ? "UTC" : input.Timezone.Trim();
        if (!ScheduleCalculator.TryResolveTimeZone(timezone, out _))
        {
            errors["timezone"] = new[] { "Unknown timezone." };
        }

        if (!ScheduleCalculator.TryParseTimeOfDay(input.TimeOfDay, out var time))
        {
            errors["timeOfDay"] = new[] { "Time of day is required in HH:mm (24-hour) format." };
        }

        int? dayOfWeek = null;
        if (frequency == CrawlFrequency.Weekly)
        {
            if (input.DayOfWeek is not (>= 0 and <= 6))
            {
                errors["dayOfWeek"] = new[] { "Day of week is required for weekly audits (0 = Sunday ... 6 = Saturday)." };
            }
            else
            {
                dayOfWeek = input.DayOfWeek;
            }
        }

        // GAP-30: Monthly needs its day of month; other frequencies store none.
        int? dayOfMonth = null;
        if (frequency == CrawlFrequency.Monthly)
        {
            if (input.DayOfMonth is not (>= 1 and <= ScheduleCalculator.MaxDayOfMonth))
            {
                errors["dayOfMonth"] = new[] { $"Day of month is required for monthly audits (1 ... {ScheduleCalculator.MaxDayOfMonth})." };
            }
            else
            {
                dayOfMonth = input.DayOfMonth;
            }
        }

        var scope = string.IsNullOrWhiteSpace(input.PageScope) ? AuditScheduleRules.ScopeAll : input.PageScope.Trim();
        if (!AuditScheduleRules.PageScopes.Contains(scope, StringComparer.OrdinalIgnoreCase))
        {
            errors["pageScope"] = new[] { "Page scope must be All or Selected." };
        }
        scope = AuditScheduleRules.PageScopes.FirstOrDefault(s => s.Equals(scope, StringComparison.OrdinalIgnoreCase)) ?? AuditScheduleRules.ScopeAll;

        string? selectedJson = null;
        if (scope == AuditScheduleRules.ScopeSelected && !errors.ContainsKey("pageScope"))
        {
            var pages = input.SelectedPages ?? Array.Empty<string>();
            if (pages.Count is 0 or > AuditScheduleRules.MaxSelectedPages)
            {
                errors["selectedPages"] = new[] { $"Choose between 1 and {AuditScheduleRules.MaxSelectedPages} pages." };
            }
            else if (Uri.TryCreate(website.Url, UriKind.Absolute, out var site))
            {
                var config = await _configs.GetByWebsiteAsync(organizationId, website.Id, ct);
                var (valid, seedErrors) = CrawlConfigurationRules.ValidateSeedUrls(
                    pages, site, CrawlConfigurationService.ReadList(config?.AllowedDomainsJson), _options);
                if (seedErrors.Count > 0)
                {
                    foreach (var (_, messages) in seedErrors)
                    {
                        errors["selectedPages"] = errors.TryGetValue("selectedPages", out var prior) ? prior.Concat(messages).ToArray() : messages;
                    }
                }
                else
                {
                    selectedJson = JsonSerializer.Serialize(valid, Json);
                }
            }
        }

        if (errors.Count > 0)
        {
            throw new ValidationException(errors);
        }

        await EnsureFrequencyAllowedAsync(organizationId, frequency, ct);

        var next = ScheduleCalculator.NextRun(frequency, timezone, dayOfWeek, time, _clock.UtcNow, dayOfMonth: dayOfMonth);
        return new AuditScheduleSave(id, organizationId, website.Id, string.IsNullOrWhiteSpace(input.Name) ? null : input.Name.Trim(),
            (int)frequency, timezone, dayOfWeek, time, scope, selectedJson, next, createdBy, dayOfMonth);
    }

    private async Task EnsureFrequencyAllowedAsync(Guid organizationId, CrawlFrequency frequency, CancellationToken ct)
    {
        if (frequency == CrawlFrequency.Daily && !await _entitlements.IsFeatureEnabledAsync(organizationId, FeatureCodes.CrawlFrequencyDaily, ct))
        {
            throw new EntitlementException(FeatureCodes.CrawlFrequencyDaily, null, 0, "Daily audits are not included in your plan. Choose a weekly schedule or upgrade.");
        }
    }

    private async Task<WebsiteRow> RequireWebsiteAsync(Guid organizationId, Guid websiteId, CancellationToken ct)
    {
        var website = await _websites.GetAsync(organizationId, websiteId, ct) ?? throw new NotFoundException("Website", websiteId);
        if (website.Status == (int)WebsiteStatus.Archived)
        {
            throw Invalid("websiteId", "An archived website cannot have audit schedules.");
        }
        return website;
    }

    private async Task<AuditScheduleRow> RequireAsync(Guid organizationId, Guid? websiteId, Guid scheduleId, CancellationToken ct)
    {
        var row = await _schedules.GetAsync(organizationId, scheduleId, ct);
        if (row is null || (websiteId is { } w && row.WebsiteId != w))
        {
            throw new NotFoundException("AuditSchedule", scheduleId);
        }
        return row;
    }

    private static string? NormalizeStatus(string? status) =>
        string.IsNullOrWhiteSpace(status) || status.Equals("All", StringComparison.OrdinalIgnoreCase) ? null : status.Trim();

    private static ValidationException Invalid(string field, string message) =>
        new(new Dictionary<string, string[]> { [field] = new[] { message } });

    private async Task<AuditScheduleDto> ToDetailAsync(Guid organizationId, AuditScheduleRow row, CancellationToken ct)
    {
        var planMax = await PlanLimitLookup.MaxPagesPerWebsiteAsync(_entitlements, organizationId, ct);
        var config = await _configs.GetByWebsiteAsync(organizationId, row.WebsiteId, ct);
        long configured = config?.MaxPages ?? _options.MaxPages;
        var estimated = (int)Math.Min(planMax ?? long.MaxValue, configured);
        if (row.PageScope == AuditScheduleRules.ScopeSelected)
        {
            estimated = Math.Min(estimated, ReadPages(row.SelectedPagesJson).Count);
        }
        return ToDto(row, planMax, estimated);
    }

    private static AuditScheduleDto ToDto(AuditScheduleRow r, long? planMax, int? estimated)
    {
        var frequency = ((CrawlFrequency)r.Frequency).ToString();
        return new AuditScheduleDto(r.Id, r.WebsiteId, r.WebsiteName, r.Name ?? $"{frequency} audit", frequency, r.Enabled, r.Status, r.Timezone,
            r.DayOfWeek, r.TimeOfDay?.ToString(@"hh\:mm"), r.PageScope, ReadPages(r.SelectedPagesJson), r.NextRunAt, r.LastRunAt,
            r.LastRunStatus, r.LastError, r.LastJobId, r.ConsecutiveFailures, planMax, estimated, r.CreatedBy, r.CreatedAt, r.DayOfMonth);
    }

    private static IReadOnlyList<string> ReadPages(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return Array.Empty<string>();
        }
        try
        {
            return JsonSerializer.Deserialize<List<string>>(json, Json) ?? new List<string>();
        }
        catch (JsonException)
        {
            return Array.Empty<string>();
        }
    }
}

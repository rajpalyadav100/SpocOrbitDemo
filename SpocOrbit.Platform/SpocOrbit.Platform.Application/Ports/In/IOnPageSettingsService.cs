using SpocOrbit.Platform.Application.Models.Crawl;

namespace SpocOrbit.Platform.Application.Ports.In;

/// <summary>
/// DG-ON-017: On-Page SEO Settings (schedule, auto-run modules, crawl scope, execution behaviour, notifications) and Run Crawl Now.
/// A facade over the existing crawl configuration, schedule, crawl job, entitlement and notification infrastructure.
/// </summary>
public interface IOnPageSettingsService
{
    /// <summary>Saved settings, or product defaults when none were saved. Another tenant's website is a 404.</summary>
    Task<OnPageSettingsDto> GetAsync(Guid organizationId, Guid userId, Guid websiteId, CancellationToken ct = default);

    /// <summary>Validates and saves the settings atomically, recalculates the next run and returns the normalized settings.</summary>
    Task<OnPageSettingsDto> SaveAsync(Guid organizationId, Guid userId, Guid websiteId, SaveOnPageSettingsInput input, CancellationToken ct = default);

    /// <summary>
    /// GAP-09: saves only the website's schedule through the same validation, plan check, next-run calculation and history as
    /// <see cref="SaveAsync"/>. This is the single schedule writer; the deprecated schedule routes call it too.
    /// </summary>
    Task<OnPageScheduleSettingsDto> SaveScheduleAsync(Guid organizationId, Guid userId, Guid websiteId, OnPageScheduleInput schedule,
        CancellationToken ct = default);

    /// <summary>
    /// GAP-09: maps the deprecated <c>PUT crawl/schedule</c> frequency (Manual/Daily/Weekly) onto <see cref="SaveScheduleAsync"/>.
    /// Manual disables the schedule and keeps its saved frequency, day, time and timezone; Daily/Weekly enable it with the saved (or
    /// default) day, time and timezone. 422 for an unknown frequency.
    /// </summary>
    Task<OnPageScheduleSettingsDto> SaveLegacyFrequencyAsync(Guid organizationId, Guid userId, Guid websiteId, string? frequency,
        CancellationToken ct = default);

    /// <summary>Queues a crawl with the saved settings through the existing job pipeline; an active crawl is returned instead.</summary>
    Task<RunCrawlNowDto> RunNowAsync(Guid organizationId, Guid userId, Guid websiteId, CancellationToken ct = default);
}

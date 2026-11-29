using System.Text.Json;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using SpocOrbit.Platform.Application.Configuration;
using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.AuditNotifications;
using SpocOrbit.Platform.Application.Models.AuditSchedule;
using SpocOrbit.Platform.Application.Models.Billing;
using SpocOrbit.Platform.Application.Models.Crawl;
using SpocOrbit.Platform.Application.Models.Websites;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Application.Ports.Out;
using SpocOrbit.Platform.Application.Services;
using SpocOrbit.Platform.Domain.Abstractions;
using SpocOrbit.Platform.Domain.Constants;
using SpocOrbit.Platform.Domain.Entities.Crawling;
using SpocOrbit.Platform.Domain.Entities.Websites;
using SpocOrbit.Platform.Domain.Enum;
using SpocOrbit.Platform.Domain.Exceptions;
using SpocOrbit.Platform.Tests.TestSupport;
using Xunit;

namespace SpocOrbit.Platform.Tests.Application;

/// <summary>DG-ON-017: On-Page SEO Settings service (defaults, registry, validation, plan limits, schedule, Run Crawl Now) with in-memory fakes.</summary>
public sealed class OnPageSettingsServiceTests
{
    private static readonly Guid Org = Guid.NewGuid();
    private static readonly Guid User = Guid.NewGuid();
    // Saturday 2026-11-21 00:00 UTC.
    private static readonly DateTimeOffset Now = new(2026, 11, 21, 0, 0, 0, TimeSpan.Zero);

    private sealed class Ctx
    {
        public required OnPageSettingsService Svc { get; init; }
        public required Guid WebsiteId { get; init; }
        public required FakeCrawlConfigRepo Configs { get; init; }
        public required FakeAuditSchedules Schedules { get; init; }
        public required FakeSettingsRepo Settings { get; init; }
        public required FakeJobs Jobs { get; init; }
        public required FakeCrawl Crawl { get; init; }
    }

    private static Ctx Build(long? planMaxPages = 25, params string[] disabledFeatures)
    {
        var websites = new FakeWebsites();
        var websiteId = websites.Seed(Org);
        var configs = new FakeCrawlConfigRepo();
        var schedules = new FakeAuditSchedules();
        var settings = new FakeSettingsRepo(configs, schedules);
        var jobs = new FakeJobs();
        var crawl = new FakeCrawl();
        var svc = new OnPageSettingsService(websites, configs, schedules, settings, jobs, crawl, new FakeNotifications(),
            new FakeEntitlements(planMaxPages, disabledFeatures), new CrawlerOptions(), new FixedClock(), NullLogger<OnPageSettingsService>.Instance);
        return new Ctx { Svc = svc, WebsiteId = websiteId, Configs = configs, Schedules = schedules, Settings = settings, Jobs = jobs, Crawl = crawl };
    }

    private static SaveOnPageSettingsInput Input(OnPageScheduleInput? schedule = null, IReadOnlyList<string>? modules = null,
        CrawlScopeInput? scope = null) => new(schedule, modules, scope, null, null);

    // ---- GET ----

    [Fact]
    public async Task Get_NoSavedSettings_ReturnsDefaultsRegistryAndPlanLimit()
    {
        var c = Build(planMaxPages: 25);

        var dto = await c.Svc.GetAsync(Org, User, c.WebsiteId);

        dto.HasSavedSettings.Should().BeFalse();
        dto.Schedule.Should().BeEquivalentTo(new { Enabled = false, Frequency = "Weekly", DayOfWeek = 1, TimeOfDay = "02:00", Timezone = "UTC" });
        dto.Modules.Where(m => m.Selectable && m.Selected).Select(m => m.Code).Should().Equal(PostCrawlModules.Defaults);
        dto.Modules.Select(m => m.Code).Should().NotContain(new[] { "Overview", "CrawlDiscovery", "PageFacts", "Reports", "WebsiteChanges" });
        dto.Modules.Single(m => m.Code == PostCrawlModules.KeywordMapping).Selectable.Should().BeFalse();
        dto.Modules.Single(m => m.Code == PostCrawlModules.AuditMonitoring).AlwaysOn.Should().BeTrue();
        dto.Scope.MaxPages.Should().Be(25);
        dto.Scope.RespectRobotsTxt.Should().BeTrue();
        dto.Execution.AvoidOverlappingJobs.Should().BeTrue();
        dto.Execution.StopAtPlanLimit.Should().BeTrue();
        dto.Limits.PlanPageLimit.Should().Be(25);
    }

    [Fact]
    public async Task Get_WebsiteOfAnotherOrganization_ThrowsNotFound()
    {
        var c = Build();

        await c.Svc.Invoking(s => s.GetAsync(Guid.NewGuid(), User, c.WebsiteId)).Should().ThrowAsync<NotFoundException>();
    }

    // ---- PUT: validation ----

    [Theory]
    [InlineData("Overview")]
    [InlineData("PageFacts")]
    [InlineData("KeywordMapping")]
    [InlineData("AuditMonitoring")]
    [InlineData("Unknown")]
    public async Task Save_NonExecutableModule_ThrowsValidationAndSavesNothing(string code)
    {
        var c = Build();

        var act = () => c.Svc.SaveAsync(Org, User, c.WebsiteId, Input(modules: new[] { PostCrawlModules.Metadata, code }));

        (await act.Should().ThrowAsync<ValidationException>()).Which.Errors.Should().ContainKey("modules");
        c.Settings.Saves.Should().BeEmpty();
    }

    [Fact]
    public async Task Save_RobotsTxtTurnedOff_ThrowsValidation()
    {
        var c = Build();

        var act = () => c.Svc.SaveAsync(Org, User, c.WebsiteId, Input(scope: new CrawlScopeInput(null, null, null, null, null, null, false)));

        (await act.Should().ThrowAsync<ValidationException>()).Which.Errors.Should().ContainKey("scope.respectRobotsTxt");
    }

    [Fact]
    public async Task Save_MaxPagesAbovePlanLimit_ThrowsValidation()
    {
        var c = Build(planMaxPages: 25);

        var act = () => c.Svc.SaveAsync(Org, User, c.WebsiteId, Input(scope: new CrawlScopeInput(null, null, 26, null, null, null, null)));

        (await act.Should().ThrowAsync<ValidationException>()).Which.Errors.Should().ContainKey("scope.maxPages");
        c.Settings.Saves.Should().BeEmpty();
    }

    [Fact]
    public async Task Save_PagesPerWebsiteRowMissing_RejectsMaxPagesInsteadOfUnlimited()
    {
        // GAP-03: a plan without a usable max_pages_per_website row allows no pages (fail-closed), not unlimited.
        var c = Build(null, FeatureCodes.MaxPagesPerWebsite);

        var act = () => c.Svc.SaveAsync(Org, User, c.WebsiteId, Input(scope: new CrawlScopeInput(null, null, 1, null, null, null, null)));

        (await act.Should().ThrowAsync<ValidationException>()).Which.Errors.Should().ContainKey("scope.maxPages");
        c.Settings.Saves.Should().BeEmpty();
    }

    [Fact]
    public async Task Save_DailyScheduleWithoutPlanFeature_ThrowsEntitlement()
    {
        var c = Build(25, FeatureCodes.CrawlFrequencyDaily);

        var act = () => c.Svc.SaveAsync(Org, User, c.WebsiteId, Input(schedule: new OnPageScheduleInput(true, "Daily", null, "02:00", "UTC")));

        await act.Should().ThrowAsync<EntitlementException>();
        c.Settings.Saves.Should().BeEmpty();
    }

    [Fact]
    public async Task Save_MonthlyWithoutDayOfMonth_ThrowsValidationAndSavesNothing()
    {
        // GAP-30
        var c = Build();

        var act = () => c.Svc.SaveAsync(Org, User, c.WebsiteId, Input(schedule: new OnPageScheduleInput(true, "Monthly", null, "02:00", "UTC")));

        (await act.Should().ThrowAsync<ValidationException>()).Which.Errors.Should().ContainKey("schedule.dayOfMonth");
        c.Settings.Saves.Should().BeEmpty();
    }

    // ---- PUT: persistence ----

    [Fact]
    public async Task Save_MonthlySchedule_PersistsDayOfMonthAndReturnsMonthly()
    {
        // GAP-30: Now is 2026-11-21, so day 15 at 02:00 UTC is next month's slot.
        var c = Build();

        var dto = await c.Svc.SaveAsync(Org, User, c.WebsiteId,
            Input(schedule: new OnPageScheduleInput(true, "Monthly", null, "02:00", "UTC", DayOfMonth: 15)));

        var save = c.Settings.Saves.Should().ContainSingle().Subject;
        save.Schedule!.Frequency.Should().Be((int)CrawlFrequency.Monthly);
        save.Schedule.DayOfMonth.Should().Be(15);
        save.Schedule.DayOfWeek.Should().BeNull();
        dto.Schedule.Should().BeEquivalentTo(new
        {
            Enabled = true, Frequency = "Monthly", DayOfMonth = (int?)15,
            NextRunAt = (DateTimeOffset?)new DateTimeOffset(2026, 12, 15, 2, 0, 0, TimeSpan.Zero)
        });
    }

    [Fact]
    public async Task Save_ValidSettings_PersistsNormalizedSettingsNextRunAndHistory()
    {
        var c = Build(planMaxPages: 25);

        var dto = await c.Svc.SaveAsync(Org, User, c.WebsiteId, Input(
            schedule: new OnPageScheduleInput(true, "weekly", 1, "02:00", "Asia/Kolkata"),
            modules: new[] { "metadata", PostCrawlModules.TechnicalSeo },
            scope: new CrawlScopeInput("XmlSitemap", "https://s.com/sitemap.xml", 20, 3, new[] { "/blog/*" }, null, true)));

        var save = c.Settings.Saves.Should().ContainSingle().Subject;
        save.CrawlSourceMode.Should().Be("XmlSitemap");
        save.DiscoverHomepage.Should().BeFalse();
        save.DiscoverSitemap.Should().BeTrue();
        JsonSerializer.Deserialize<string[]>(save.PostCrawlModulesJson!).Should().Equal(PostCrawlModules.TechnicalSeo, PostCrawlModules.Metadata);
        // Next Monday 02:00 IST (UTC+05:30) = Sunday 20:30 UTC.
        save.Schedule!.NextRunAt.Should().Be(new DateTimeOffset(2026, 11, 22, 20, 30, 0, TimeSpan.Zero));
        save.ScheduleEventType.Should().Be(CrawlSettingsEventTypes.ScheduleEnabled);
        save.PreviousJson.Should().BeNull();
        save.ActorUserId.Should().Be(User);

        dto.Schedule.Enabled.Should().BeTrue();
        dto.Schedule.NextRunAt.Should().Be(new DateTimeOffset(2026, 11, 22, 20, 30, 0, TimeSpan.Zero));
        dto.Scope.SourceMode.Should().Be("XmlSitemap");
        dto.Scope.MaxPages.Should().Be(20);
        dto.Scope.IncludePatterns.Should().Equal("/blog/*");
        dto.Modules.Where(m => m.Selectable && m.Selected).Select(m => m.Code).Should().Equal(PostCrawlModules.TechnicalSeo, PostCrawlModules.Metadata);
    }

    [Fact]
    public async Task Save_CrawlReportPreference_PersistsIt_AndKeepsOtherNotificationAndCrawlSettings()
    {
        var c = Build();
        await c.Svc.SaveAsync(Org, User, c.WebsiteId, Input(modules: new[] { PostCrawlModules.Metadata }));

        var dto = await c.Svc.SaveAsync(Org, User, c.WebsiteId,
            new SaveOnPageSettingsInput(null, null, null, null, new CrawlNotificationInput(null, null, null, ReportOnManualCompletion: true)));

        dto.Notifications.Should().Be(new CrawlNotificationSettingsDto(CrawlCompleted: true, CrawlFailed: true, LimitReached: true,
            CrawlPartial: true, ReportOnScheduledCompletion: false, ReportOnManualCompletion: true));
        dto.Modules.Where(m => m.Selectable && m.Selected).Select(m => m.Code).Should().Equal(PostCrawlModules.Metadata);
    }

    // ---- Run Crawl Now ----

    [Fact]
    public async Task RunNow_NoActiveCrawl_QueuesJobAndRecordsHistory()
    {
        var c = Build();

        var result = await c.Svc.RunNowAsync(Org, User, c.WebsiteId);

        result.AlreadyRunning.Should().BeFalse();
        result.JobId.Should().Be(c.Crawl.Created.Single());
        c.Settings.Events.Should().ContainSingle(e => e.Type == CrawlSettingsEventTypes.RunNowRequested && e.JobId == result.JobId);
    }

    [Fact]
    public async Task RunNow_CrawlAlreadyRunning_ReturnsExistingJobWithoutNewHistory()
    {
        var c = Build();
        var running = new CrawlJobRow { Id = Guid.NewGuid(), WebsiteId = c.WebsiteId, OrganizationId = Org, Status = (int)CrawlJobStatus.Running };
        c.Jobs.Active = running;
        c.Crawl.Existing = running;

        var result = await c.Svc.RunNowAsync(Org, User, c.WebsiteId);

        result.AlreadyRunning.Should().BeTrue();
        result.JobId.Should().Be(running.Id);
        c.Settings.Events.Should().BeEmpty();
    }

    [Fact]
    public async Task RunNow_WebsiteOfAnotherOrganization_ThrowsNotFound()
    {
        var c = Build();

        await c.Svc.Invoking(s => s.RunNowAsync(Guid.NewGuid(), User, c.WebsiteId)).Should().ThrowAsync<NotFoundException>();
        c.Crawl.Created.Should().BeEmpty();
    }

    // ---- GAP-09: one schedule writer (deprecated PUT crawl/schedule goes through it) ----

    [Fact]
    public async Task SaveLegacyFrequency_Weekly_KeepsSavedDayTimeAndTimezone_SoSettingsAndScheduleRowMatch()
    {
        var c = Build();
        await c.Svc.SaveScheduleAsync(Org, User, c.WebsiteId, new OnPageScheduleInput(false, "Weekly", 2, "09:00", "Europe/Berlin"));

        var legacy = await c.Svc.SaveLegacyFrequencyAsync(Org, User, c.WebsiteId, "weekly");

        // The Schedules page reads this same row.
        c.Schedules.Rows.Should().ContainSingle().Which.Should().BeEquivalentTo(new
        {
            Enabled = true, Status = AuditScheduleRules.Active, Frequency = (int)CrawlFrequency.Weekly, DayOfWeek = (int?)2,
            TimeOfDay = (TimeSpan?)new TimeSpan(9, 0, 0), Timezone = "Europe/Berlin"
        });
        // Next Tuesday 09:00 CET (UTC+1) = 08:00 UTC, not "now + 7 days".
        legacy.NextRunAt.Should().Be(new DateTimeOffset(2026, 11, 24, 8, 0, 0, TimeSpan.Zero));
        (await c.Svc.GetAsync(Org, User, c.WebsiteId)).Schedule.Should().Be(legacy);
        c.Settings.Saves.Last().ScheduleEventType.Should().Be(CrawlSettingsEventTypes.ScheduleEnabled);
    }

    [Fact]
    public async Task SaveLegacyFrequency_Manual_DisablesAndKeepsSavedFrequency()
    {
        var c = Build();
        await c.Svc.SaveScheduleAsync(Org, User, c.WebsiteId, new OnPageScheduleInput(true, "Daily", null, "06:30", "UTC"));

        var legacy = await c.Svc.SaveLegacyFrequencyAsync(Org, User, c.WebsiteId, "Manual");

        legacy.Should().BeEquivalentTo(new { Enabled = false, Frequency = "Daily", TimeOfDay = "06:30", NextRunAt = (DateTimeOffset?)null });
        c.Schedules.Rows.Single().Should().BeEquivalentTo(new { Frequency = (int)CrawlFrequency.Daily, Status = AuditScheduleRules.Disabled });
        c.Settings.Saves.Last().ScheduleEventType.Should().Be(CrawlSettingsEventTypes.ScheduleDisabled);
    }

    [Fact]
    public async Task SaveLegacyFrequency_DailyWithoutPlanFeature_ThrowsEntitlementAndSavesNothing()
    {
        var c = Build(25, FeatureCodes.CrawlFrequencyDaily);

        await c.Svc.Invoking(s => s.SaveLegacyFrequencyAsync(Org, User, c.WebsiteId, "Daily")).Should().ThrowAsync<EntitlementException>();
        c.Settings.Saves.Should().BeEmpty();
    }

    [Fact]
    public async Task SaveLegacyFrequency_UnknownFrequency_ThrowsValidation()
    {
        var c = Build();

        (await c.Svc.Invoking(s => s.SaveLegacyFrequencyAsync(Org, User, c.WebsiteId, "Hourly")).Should().ThrowAsync<ValidationException>())
            .Which.Errors.Should().ContainKey("frequency");
    }

    [Fact]
    public async Task SaveLegacyFrequency_WebsiteOfAnotherOrganization_ThrowsNotFound()
    {
        var c = Build();

        await c.Svc.Invoking(s => s.SaveLegacyFrequencyAsync(Guid.NewGuid(), User, c.WebsiteId, "Weekly")).Should().ThrowAsync<NotFoundException>();
        c.Settings.Saves.Should().BeEmpty();
    }

    [Fact]
    public async Task SaveSchedule_FirstSaveWithoutScope_KeepsHomepageAndSitemapDiscovery()
    {
        var c = Build();

        await c.Svc.SaveScheduleAsync(Org, User, c.WebsiteId, new OnPageScheduleInput(true, "Weekly", 1, "02:00", "UTC"));

        c.Settings.Saves.Single().Should().BeEquivalentTo(new { DiscoverHomepage = true, DiscoverSitemap = true });
    }

    // ---------------- fakes ----------------

    private sealed class FixedClock : IClock { public DateTimeOffset UtcNow => Now; }

    private sealed class FakeWebsites : IWebsiteRepository
    {
        private readonly Dictionary<Guid, WebsiteRow> _rows = new();
        public Guid Seed(Guid org)
        {
            var id = Guid.NewGuid();
            _rows[id] = new WebsiteRow { Id = id, OrganizationId = org, Name = "S", Url = "https://s.com", Status = 0,
                VerificationStatus = (int)WebsiteVerificationStatus.Verified, CreatedAt = Now, UpdatedAt = Now };
            return id;
        }
        public Task<WebsiteRow?> GetAsync(Guid org, Guid id, CancellationToken ct = default)
            => Task.FromResult(_rows.TryGetValue(id, out var r) && r.OrganizationId == org ? r : null);
        public Task AddAsync(Website website, CancellationToken ct = default) => Task.CompletedTask;
        public Task<IReadOnlyList<WebsiteRow>> ListAsync(Guid o, bool a, CancellationToken ct = default) => Task.FromResult<IReadOnlyList<WebsiteRow>>(Array.Empty<WebsiteRow>());
        public Task<bool> UrlExistsAsync(Guid o, string u, Guid? e, CancellationToken ct = default) => Task.FromResult(false);
        public Task UpdateAsync(Guid o, Guid i, string n, string u, int s, int v, CancellationToken ct = default) => Task.CompletedTask;
        public Task UpdateVerificationStatusAsync(Guid o, Guid i, int v, CancellationToken ct = default) => Task.CompletedTask;
        public Task UpdateRenderModeAsync(Guid o, Guid i, int r, CancellationToken ct = default) => Task.CompletedTask;
        public Task<int> CountActiveAsync(Guid o, CancellationToken ct = default) => Task.FromResult(0);
        public Task DeleteAsync(Guid o, Guid i, CancellationToken ct = default) => Task.CompletedTask;
    }

    private sealed class FakeAuditSchedules : IAuditScheduleRepository
    {
        public readonly List<AuditScheduleRow> Rows = new();
        public Task<AuditScheduleRow?> GetByWebsiteAsync(Guid organizationId, Guid websiteId, CancellationToken ct = default) =>
            Task.FromResult(Rows.FirstOrDefault(r => r.OrganizationId == organizationId && r.WebsiteId == websiteId));
        public Task<AuditScheduleRow?> GetAsync(Guid organizationId, Guid scheduleId, CancellationToken ct = default) =>
            Task.FromResult(Rows.FirstOrDefault(r => r.OrganizationId == organizationId && r.Id == scheduleId));
        public Task<RowPage<AuditScheduleRow>> ListAsync(Guid o, Guid? w, string? s, int p, int ps, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<AuditScheduleRow> UpsertAsync(AuditScheduleSave schedule, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<int> SetStatusAsync(Guid o, Guid s, string st, bool e, DateTimeOffset? n, CancellationToken ct = default) => throw new NotSupportedException();
        public Task RecordRunAsync(Guid s, string r, string? e, Guid? j, int c, bool d, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<RowPage<AuditScheduleExecutionRow>> ListExecutionsAsync(Guid o, Guid s, int p, int ps, CancellationToken ct = default) => throw new NotSupportedException();
    }

    /// <summary>Records saves/events and applies a save to the config and schedule fakes, as the transactional SQL does.</summary>
    private sealed class FakeSettingsRepo : ICrawlSettingsRepository
    {
        private readonly FakeCrawlConfigRepo _configs;
        private readonly FakeAuditSchedules _schedules;
        public readonly List<CrawlSettingsSave> Saves = new();
        public readonly List<(string Type, Guid? JobId)> Events = new();

        public FakeSettingsRepo(FakeCrawlConfigRepo configs, FakeAuditSchedules schedules)
        {
            _configs = configs;
            _schedules = schedules;
        }

        public Task SaveAsync(CrawlSettingsSave s, CancellationToken ct = default)
        {
            Saves.Add(s);
            _configs.Rows.RemoveAll(r => r.WebsiteId == s.WebsiteId);
            _configs.Seed(s.OrganizationId, s.WebsiteId, r =>
            {
                r.Id = s.ConfigurationId;
                r.MaxPages = s.MaxPages;
                r.MaxDepth = s.MaxDepth;
                r.DiscoverHomepage = s.DiscoverHomepage;
                r.DiscoverSitemap = s.DiscoverSitemap;
                r.CrawlSourceMode = s.CrawlSourceMode;
                r.SitemapUrl = s.SitemapUrl;
                r.IncludePatternsJson = s.IncludePatternsJson;
                r.ExcludePatternsJson = s.ExcludePatternsJson;
                r.PostCrawlModulesJson = s.PostCrawlModulesJson;
                r.SkipUnchangedPages = s.SkipUnchangedPages;
                r.RetryFailedPages = s.RetryFailedPages;
                r.MaxPageRetries = s.MaxPageRetries;
            });
            if (s.Schedule is { } sc)
            {
                _schedules.Rows.RemoveAll(r => r.WebsiteId == s.WebsiteId);
                _schedules.Rows.Add(new AuditScheduleRow
                {
                    Id = sc.ScheduleId, OrganizationId = s.OrganizationId, WebsiteId = s.WebsiteId, Frequency = sc.Frequency,
                    Enabled = sc.Enabled, Status = sc.Enabled ? AuditScheduleRules.Active : AuditScheduleRules.Disabled,
                    Timezone = sc.Timezone, DayOfWeek = sc.DayOfWeek, DayOfMonth = sc.DayOfMonth, TimeOfDay = sc.TimeOfDay, NextRunAt = sc.NextRunAt
                });
            }
            return Task.CompletedTask;
        }

        public Task AddEventAsync(Guid o, Guid w, string eventType, Guid? crawlJobId, Guid? actor, string? json, CancellationToken ct = default)
        {
            Events.Add((eventType, crawlJobId));
            return Task.CompletedTask;
        }

        public Task<IReadOnlyList<string>> ListPreviousCrawlUrlsAsync(Guid o, Guid w, Guid e, int l, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<string>>(Array.Empty<string>());

        public Task<IReadOnlyList<Guid>> ListChangedPageIdsAsync(Guid o, Guid w, Guid j, int l, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<Guid>>(Array.Empty<Guid>());
    }

    private sealed class FakeJobs : ICrawlJobRepository
    {
        public CrawlJobRow? Active;
        public Task<CrawlJobRow?> GetActiveByWebsiteAsync(Guid websiteId, CancellationToken ct = default) =>
            Task.FromResult(Active is not null && Active.WebsiteId == websiteId ? Active : null);
        public Task AddAsync(CrawlJob job, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<CrawlJobRow?> GetAsync(Guid o, Guid id, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<CrawlJobRow?> GetByIdempotencyKeyAsync(Guid w, string k, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<CrawlJobRow?> GetLatestByWebsiteAsync(Guid o, Guid w, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<CrawlJobRow?> GetLatestCompletedByWebsiteAsync(Guid o, Guid w, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<IReadOnlyList<CrawlJobRow>> ListByWebsiteAsync(Guid o, Guid w, int l, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<int> TransitionStatusAsync(Guid j, int f, int t, DateTimeOffset? s, DateTimeOffset? c, string? e, Guid? leaseOwner, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<CrawlJobRow?> ClaimNextPendingAsync(DateTimeOffset s, int leaseSeconds, int staleMinutes, CancellationToken ct = default) => throw new NotSupportedException();
        public Task SetPagesCrawledAsync(Guid j, int p, Guid? leaseOwner, CancellationToken ct = default) => throw new NotSupportedException();
    }

    /// <summary>Mirrors CrawlService.CreateJobAsync's contract: an active job is returned instead of creating one.</summary>
    private sealed class FakeCrawl : ICrawlService
    {
        public CrawlJobRow? Existing;
        public readonly List<Guid> Created = new();

        public Task<CrawlJobDto> CreateJobAsync(Guid organizationId, Guid websiteId, CreateCrawlJobInput input, CancellationToken ct = default)
        {
            if (Existing is not null)
            {
                return Task.FromResult(new CrawlJobDto(Existing.Id, websiteId, "Running", Now, Now, null, 0, null));
            }
            var id = Guid.NewGuid();
            Created.Add(id);
            return Task.FromResult(new CrawlJobDto(id, websiteId, "Pending", Now, null, null, 0, null));
        }

        public Task<CrawlJobDto> CancelJobAsync(Guid o, Guid j, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<IReadOnlyList<CrawlJobDto>> ListJobsAsync(Guid o, Guid w, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<CrawlStatusDto> GetStatusAsync(Guid o, Guid w, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<CrawlScheduleDto> SetScheduleAsync(Guid o, Guid w, SetScheduleInput i, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<CrawlJobDto> TransitionAsync(Guid o, Guid j, CrawlJobStatus t, CancellationToken ct = default) => throw new NotSupportedException();
    }

    private sealed class FakeNotifications : IAuditNotificationService
    {
        private AuditNotificationPreferencesDto _prefs = new(true, true, true, true, true, true, true, true, false, true);
        public Task<AuditNotificationPreferencesDto> GetPreferencesAsync(Guid o, Guid u, CancellationToken ct = default) => Task.FromResult(_prefs);
        public Task<AuditNotificationPreferencesDto> UpdatePreferencesAsync(Guid o, Guid u, AuditNotificationPreferencesDto p, CancellationToken ct = default)
        {
            _prefs = p;
            return Task.FromResult(p);
        }
        public Task NotifyJobFinishedAsync(Guid o, Guid w, Guid j, CancellationToken ct = default) => Task.CompletedTask;
        public Task NotifyCrawlReportAsync(Guid o, Guid w, Guid j, CancellationToken ct = default) => Task.CompletedTask;
        public Task NotifyScheduledRunAsync(Guid o, Guid w, Guid s, Guid j, CancellationToken ct = default) => Task.CompletedTask;
        public Task<int> RetryFailedDeliveriesAsync(int m, TimeSpan w, int b, CancellationToken ct = default) => Task.FromResult(0);
        public Task<PagedResult<AuditNotificationHistoryDto>> ListHistoryAsync(Guid o, Guid? w, string? s, int p, int ps, CancellationToken ct = default) =>
            throw new NotSupportedException();
    }

    /// <summary>Plan with an optional pages-per-website limit and selected features switched off.</summary>
    private sealed class FakeEntitlements : IEntitlementService
    {
        private readonly long? _maxPages;
        private readonly HashSet<string> _disabled;
        public FakeEntitlements(long? maxPages, IEnumerable<string> disabled)
        {
            _maxPages = maxPages;
            _disabled = disabled.ToHashSet();
        }
        public Task<bool> IsFeatureEnabledAsync(Guid organizationId, string featureCode, CancellationToken ct = default) =>
            Task.FromResult(!_disabled.Contains(featureCode));
        public Task EnsureWithinLimitAsync(Guid organizationId, string featureCode, long increment = 1, CancellationToken ct = default) => Task.CompletedTask;
        public Task RecordUsageAsync(Guid organizationId, string featureCode, long delta, Guid? actorUserId = null, string? note = null, CancellationToken ct = default) =>
            Task.CompletedTask;
        public Task<UsageSnapshot> GetSnapshotAsync(Guid organizationId, CancellationToken ct = default)
        {
            // GAP-03: null limit = enabled row without a limit; listing max_pages_per_website as disabled = no usable row.
            IReadOnlyList<UsageItem> items = _disabled.Contains(FeatureCodes.MaxPagesPerWebsite)
                ? Array.Empty<UsageItem>()
                : new[] { new UsageItem(FeatureCodes.MaxPagesPerWebsite, _maxPages, 0, _maxPages, true, false) };
            return Task.FromResult(new UsageSnapshot(organizationId, items));
        }
    }
}

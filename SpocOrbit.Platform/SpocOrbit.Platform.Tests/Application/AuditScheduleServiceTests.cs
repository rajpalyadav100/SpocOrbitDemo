using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using SpocOrbit.Platform.Application.Configuration;
using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.AuditSchedule;
using SpocOrbit.Platform.Application.Models.Billing;
using SpocOrbit.Platform.Application.Models.Crawl;
using SpocOrbit.Platform.Application.Models.Websites;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Application.Ports.Out;
using SpocOrbit.Platform.Application.Services;
using SpocOrbit.Platform.Domain.Abstractions;
using SpocOrbit.Platform.Domain.Constants;
using SpocOrbit.Platform.Domain.Entities.Websites;
using SpocOrbit.Platform.Domain.Enum;
using SpocOrbit.Platform.Tests.TestSupport;
using Xunit;

namespace SpocOrbit.Platform.Tests.Application;

/// <summary>
/// GAP-09: the deprecated audit-schedules writes keep working on the same schedule row and record their changes in the Settings
/// page history (crawl_settings_events), like PUT crawl-settings does.
/// </summary>
public sealed class AuditScheduleServiceTests
{
    private static readonly Guid Org = Guid.NewGuid();
    private static readonly Guid User = Guid.NewGuid();
    private static readonly DateTimeOffset Now = new(2026, 11, 21, 0, 0, 0, TimeSpan.Zero);

    private static (AuditScheduleService Svc, Guid WebsiteId, FakeHistory History) Build()
    {
        var websites = new FakeWebsites();
        var websiteId = websites.Seed(Org);
        var history = new FakeHistory();
        var svc = new AuditScheduleService(new FakeSchedules(), websites, new FakeCrawlConfigRepo(), new FakeEntitlements(), new CrawlerOptions(),
            new FixedClock(), history, NullLogger<AuditScheduleService>.Instance);
        return (svc, websiteId, history);
    }

    private static AuditScheduleInput Weekly() => new("Nightly", "Weekly", "UTC", 1, "02:00", null, null);

    [Fact]
    public async Task Create_RecordsSettingsHistoryWithTheCaller()
    {
        var (svc, websiteId, history) = Build();

        await svc.CreateAsync(Org, User, websiteId, Weekly());

        history.Events.Should().Equal(
            (CrawlSettingsEventTypes.SettingsUpdated, (Guid?)User),
            (CrawlSettingsEventTypes.ScheduleEnabled, (Guid?)User));
    }

    [Fact]
    public async Task SetStatus_Disabled_RecordsScheduleDisabled()
    {
        var (svc, websiteId, history) = Build();
        var created = await svc.CreateAsync(Org, User, websiteId, Weekly());
        history.Events.Clear();

        var dto = await svc.SetStatusAsync(Org, User, websiteId, created.Id, AuditScheduleRules.Disabled);

        dto.Enabled.Should().BeFalse();
        history.Events.Should().ContainSingle().Which.Should().Be((CrawlSettingsEventTypes.ScheduleDisabled, (Guid?)User));
    }

    // ---------------- fakes ----------------

    private sealed class FixedClock : IClock { public DateTimeOffset UtcNow => Now; }

    private sealed class FakeHistory : ICrawlSettingsRepository
    {
        public readonly List<(string Type, Guid? Actor)> Events = new();
        public Task AddEventAsync(Guid o, Guid w, string eventType, Guid? crawlJobId, Guid? actor, string? json, CancellationToken ct = default)
        {
            Events.Add((eventType, actor));
            return Task.CompletedTask;
        }
        public Task SaveAsync(CrawlSettingsSave save, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<IReadOnlyList<string>> ListPreviousCrawlUrlsAsync(Guid o, Guid w, Guid e, int l, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<IReadOnlyList<Guid>> ListChangedPageIdsAsync(Guid o, Guid w, Guid j, int l, CancellationToken ct = default) => throw new NotSupportedException();
    }

    /// <summary>One row per website, as crawl_schedules; upsert keeps status/enabled on update like the SQL MERGE.</summary>
    private sealed class FakeSchedules : IAuditScheduleRepository
    {
        private readonly List<AuditScheduleRow> _rows = new();
        public Task<AuditScheduleRow?> GetAsync(Guid o, Guid id, CancellationToken ct = default) =>
            Task.FromResult(_rows.FirstOrDefault(r => r.OrganizationId == o && r.Id == id));
        public Task<AuditScheduleRow?> GetByWebsiteAsync(Guid o, Guid w, CancellationToken ct = default) =>
            Task.FromResult(_rows.FirstOrDefault(r => r.OrganizationId == o && r.WebsiteId == w));
        public Task<AuditScheduleRow> UpsertAsync(AuditScheduleSave s, CancellationToken ct = default)
        {
            var row = _rows.FirstOrDefault(r => r.WebsiteId == s.WebsiteId);
            if (row is null)
            {
                row = new AuditScheduleRow { Id = s.Id, OrganizationId = s.OrganizationId, WebsiteId = s.WebsiteId, Enabled = true, Status = AuditScheduleRules.Active };
                _rows.Add(row);
            }
            row.Name = s.Name;
            row.Frequency = s.Frequency;
            row.Timezone = s.Timezone;
            row.DayOfWeek = s.DayOfWeek;
            row.TimeOfDay = s.TimeOfDay;
            row.PageScope = s.PageScope;
            row.NextRunAt = s.NextRunAt;
            return Task.FromResult(row);
        }
        public Task<int> SetStatusAsync(Guid o, Guid id, string status, bool enabled, DateTimeOffset? next, CancellationToken ct = default)
        {
            var row = _rows.Single(r => r.OrganizationId == o && r.Id == id);
            row.Status = status;
            row.Enabled = enabled;
            return Task.FromResult(1);
        }
        public Task<RowPage<AuditScheduleRow>> ListAsync(Guid o, Guid? w, string? s, int p, int ps, CancellationToken ct = default) => throw new NotSupportedException();
        public Task RecordRunAsync(Guid s, string r, string? e, Guid? j, int c, bool d, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<RowPage<AuditScheduleExecutionRow>> ListExecutionsAsync(Guid o, Guid s, int p, int ps, CancellationToken ct = default) => throw new NotSupportedException();
    }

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

    /// <summary>Every feature on; a 100-page website limit.</summary>
    private sealed class FakeEntitlements : IEntitlementService
    {
        public Task<bool> IsFeatureEnabledAsync(Guid organizationId, string featureCode, CancellationToken ct = default) => Task.FromResult(true);
        public Task EnsureWithinLimitAsync(Guid organizationId, string featureCode, long increment = 1, CancellationToken ct = default) => Task.CompletedTask;
        public Task RecordUsageAsync(Guid organizationId, string featureCode, long delta, Guid? actorUserId = null, string? note = null, CancellationToken ct = default) =>
            Task.CompletedTask;
        public Task<UsageSnapshot> GetSnapshotAsync(Guid organizationId, CancellationToken ct = default) =>
            Task.FromResult(new UsageSnapshot(organizationId, new[] { new UsageItem(FeatureCodes.MaxPagesPerWebsite, 100, 0, 100, true, false) }));
    }
}

using Microsoft.Extensions.Logging.Abstractions;
using SpocOrbit.Platform.Application.Models.Billing;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Application.Services;
using SpocOrbit.Platform.Domain.Constants;
using SpocOrbit.Platform.Domain.Exceptions;
using SpocOrbit.Platform.Tests.TestSupport;
using FluentAssertions;
using Xunit;

namespace SpocOrbit.Platform.Tests.Application;

/// <summary>BE-ON-010.1/.7: keyword mapping rules (one active primary per page, no duplicate keyword, website scoping, audited changes). In-memory fakes, no database.</summary>
public sealed class KeywordMappingServiceTests
{
    private static readonly Guid Org = Guid.NewGuid();
    private static readonly Guid Site = Guid.NewGuid();
    private static readonly Guid User = Guid.NewGuid();

    private static (KeywordMappingService Svc, FakeKeywordRepo Repo) Build(long? mappingLimit = null)
    {
        var repo = new FakeKeywordRepo();
        var svc = new KeywordMappingService(repo, new FakeCannibalizationRepo(), new FakeCrawlRunRepo(), new FakeWebsiteRepo(Org, Site),
            new FakeMetricsProvider(), new FixedClock(), NullLogger<KeywordMappingService>.Instance,
            mappingLimit is { } limit ? new MappingLimitMeter(repo, limit) : null);
        return (svc, repo);
    }

    // ---- GAP-14: onpage_keyword_mappings plan limit ----

    [Fact]
    public async Task Create_AtKeywordMappingLimit_Throws402AndCreatesNothing()
    {
        var (svc, repo) = Build(mappingLimit: 1);
        await svc.CreateAsync(Org, User, Site, "/a", "first", "Primary", null, null);

        await svc.Invoking(s => s.CreateAsync(Org, User, Site, "/b", "second", "Primary", null, null))
            .Should().ThrowAsync<EntitlementException>();
        repo.Mappings.Should().ContainSingle();
    }

    /// <summary>Meter fake: a live count of the organization's active mappings against a fixed limit.</summary>
    private sealed class MappingLimitMeter : IOnPageUsageMeter
    {
        private readonly FakeKeywordRepo _repo;
        private readonly long _limit;
        public MappingLimitMeter(FakeKeywordRepo repo, long limit) { _repo = repo; _limit = limit; }

        public async Task EnsureAsync(Guid organizationId, string featureCode, long increment = 1, CancellationToken ct = default)
        {
            var used = await _repo.CountActiveByOrganizationAsync(organizationId, ct);
            if (featureCode == FeatureCodes.OnPageKeywordMappings && used + increment > _limit)
                throw new EntitlementException(featureCode, _limit, used, "Keyword mapping limit reached.");
        }
        public Task RecordAsync(Guid organizationId, string featureCode, long delta, Guid? actorUserId = null, string? note = null, CancellationToken ct = default) =>
            Task.CompletedTask;
        public Task<OnPageUsageSnapshot> GetSnapshotAsync(Guid organizationId, CancellationToken ct = default) =>
            Task.FromResult(new OnPageUsageSnapshot(organizationId, Array.Empty<OnPageUsageItem>()));
    }

    [Fact]
    public async Task Create_PrimaryAndSecondaryKeywords_AreReturnedOnOnePage_WithMetricsUnavailable()
    {
        var (svc, repo) = Build();

        await svc.CreateAsync(Org, User, Site, "/products/seo-audit", "SEO  Audit", "Primary", null, null);
        await svc.CreateAsync(Org, User, Site, "/products/seo-audit", "website audit", "Secondary", "Import", "Commercial");
        var page = await svc.CreateAsync(Org, User, Site, "https://example.com/products/seo-audit/", "seo tool", "Secondary", null, null);

        page.PageUrl.Should().Be("https://example.com/products/seo-audit");
        page.Primary!.Keyword.Should().Be("SEO Audit");
        page.Secondary.Select(s => s.Keyword).Should().BeEquivalentTo("website audit", "seo tool");
        page.Primary.Metrics.Available.Should().BeFalse("no authorized provider supplied metrics, so none are invented");
        page.Primary.Metrics.SearchVolume.Should().BeNull();
        repo.History.Should().HaveCount(3).And.OnlyContain(h => h.Action == "Created");
    }

    [Fact]
    public async Task Create_SecondPrimaryOnSamePage_ThrowsConflict()
    {
        var (svc, _) = Build();
        await svc.CreateAsync(Org, User, Site, "/a", "seo audit", "Primary", null, null);

        var act = () => svc.CreateAsync(Org, User, Site, "/A/", "seo tools", "Primary", null, null);

        await act.Should().ThrowAsync<ConflictException>().WithMessage("*already has an active primary*");
    }

    [Fact]
    public async Task Create_SameKeywordTwiceOnPage_ThrowsConflict_AndKeywordIsReusedAcrossPages()
    {
        var (svc, repo) = Build();
        await svc.CreateAsync(Org, User, Site, "/a", "seo audit", "Secondary", null, null);

        var duplicate = () => svc.CreateAsync(Org, User, Site, "/a", "SEO AUDIT", "Secondary", null, null);
        await duplicate.Should().ThrowAsync<ConflictException>();

        await svc.CreateAsync(Org, User, Site, "/b", "seo audit", "Primary", null, null);
        repo.Keywords.Should().HaveCount(1, "the shared library keeps one record per keyword");
        repo.Mappings.Select(m => m.KeywordId).Distinct().Should().HaveCount(1);
    }

    [Fact]
    public async Task Create_PageOnAnotherDomain_ThrowsValidation()
    {
        var (svc, _) = Build();

        var act = () => svc.CreateAsync(Org, User, Site, "https://other.com/a", "seo audit", "Primary", null, null);

        await act.Should().ThrowAsync<ValidationException>();
    }

    [Fact]
    public async Task Create_WebsiteOfAnotherOrganization_ThrowsNotFound()
    {
        var (svc, repo) = Build();

        var act = () => svc.CreateAsync(Guid.NewGuid(), User, Site, "/a", "seo audit", "Primary", null, null);

        await act.Should().ThrowAsync<NotFoundException>();
        repo.Mappings.Should().BeEmpty();
    }

    [Fact]
    public async Task Update_ChangingThePrimaryKeyword_RecordsPreviousAndNewKeywordInHistory()
    {
        var (svc, repo) = Build();
        var created = await svc.CreateAsync(Org, User, Site, "/a", "seo audit", "Primary", null, null);

        var page = await svc.UpdateAsync(Org, User, Site, created.MappingId!.Value, "site audit", null, null);

        page.Primary!.Keyword.Should().Be("site audit");
        repo.History.Last().Should().Be((created.MappingId.Value, "Updated", "seo audit", "site audit", "Primary", "Primary"));
    }

    [Fact]
    public async Task Update_SecondaryToPrimaryWhenPageHasPrimary_ThrowsConflict()
    {
        var (svc, _) = Build();
        await svc.CreateAsync(Org, User, Site, "/a", "seo audit", "Primary", null, null);
        var secondary = await svc.CreateAsync(Org, User, Site, "/a", "seo tool", "Secondary", null, null);

        var act = () => svc.UpdateAsync(Org, User, Site, secondary.Secondary.Single().MappingId, null, "Primary", null);

        await act.Should().ThrowAsync<ConflictException>();
    }

    [Fact]
    public async Task Archive_KeepsTheMappingForHistory_AndFreesThePrimarySlot()
    {
        var (svc, repo) = Build();
        var created = await svc.CreateAsync(Org, User, Site, "/a", "seo audit", "Primary", null, null);

        await svc.ArchiveAsync(Org, User, Site, created.MappingId!.Value);
        await svc.CreateAsync(Org, User, Site, "/a", "seo tools", "Primary", null, null);

        repo.Mappings.Should().Contain(m => m.Id == created.MappingId && m.Status == "Archived");
        repo.History.Should().Contain(h => h.MappingId == created.MappingId && h.Action == "Archived");
    }
}

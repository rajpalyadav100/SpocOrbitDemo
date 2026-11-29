using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using SpocOrbit.Platform.Application.Configuration;
using SpocOrbit.Platform.Application.Models.Recommendations;
using SpocOrbit.Platform.Application.Ports.Out;
using SpocOrbit.Platform.Application.Services;
using SpocOrbit.Platform.Domain.Exceptions;
using SpocOrbit.Platform.Tests.TestSupport;
using Xunit;

namespace SpocOrbit.Platform.Tests.Application;

/// <summary>BE-ON-011.3/.9: AI generation - suggestion-only output, entitlement before the provider call, and no charge for failed, invalid or retried generations.</summary>
public sealed class RecommendationAiServiceTests
{
    private const string ValidJson = "{\"title\":\"Fast SEO Audits\",\"metaDescription\":\"Audit your site in minutes.\",\"explanation\":\"Short and clear.\"}";

    private sealed class Env
    {
        public readonly Guid Org = Guid.NewGuid();
        public readonly Guid Actor = Guid.NewGuid();
        public readonly Guid Site;
        public readonly Guid Page = Guid.NewGuid();
        public readonly RecFakeRepo Repo = new();
        public readonly RecFakeAiUsage Usage = new();
        public readonly RecFakeAiClient Client = new();
        public readonly RecFakeEntitlements Entitlements = new();
        public readonly RecommendationAiService Svc;

        public Env()
        {
            var sites = new RecFakeWebsites();
            Site = sites.Seed(Org);
            Repo.Pages.Add(new PageContextRow { CrawlPageId = Page, CrawlJobId = Guid.NewGuid(), Url = "https://example.com/a", PageTitle = "Old title", HasPageFacts = true });
            Client.Response = new RecommendationAiResponse(ValidJson, "test-model", AiFailure.None);
            Svc = new RecommendationAiService(Repo, new RecFakeSettings(), Usage, Client, Entitlements, new RecFakePlans(), sites, new RecommendationAiOptions(),
                new RecFixedClock(new DateTimeOffset(2026, 11, 9, 12, 0, 0, TimeSpan.Zero)), NullLogger<RecommendationAiService>.Instance);
        }

        public AiGenerateInput Input(string? key = null, string pageUrl = "https://example.com/a") =>
            new(Site, null, pageUrl, "TitleMeta", new[] { "seo audit" }, null, null, "Professional", "Standard", true, null, key);
    }

    [Fact]
    public async Task Generate_Success_ReturnsASuggestionAndChargesOnce()
    {
        var e = new Env();

        var result = await e.Svc.GenerateAsync(e.Org, e.Actor, e.Input("k1"));

        result.IsSuggestion.Should().BeTrue();
        result.Title.Should().Be("Fast SEO Audits");
        result.CreditsUsed.Should().Be(10);
        e.Entitlements.Recorded.Should().Equal(10);
        e.Usage.Rows.Should().ContainSingle(r => r.OrganizationId == e.Org && r.GenerationType == "TitleMeta");
    }

    [Fact]
    public async Task Generate_WhenPlanLimitReached_BlocksBeforeTheProviderIsCalled()
    {
        var e = new Env();
        e.Entitlements.BlockLimit = true;

        var act = () => e.Svc.GenerateAsync(e.Org, e.Actor, e.Input("k2"));

        await act.Should().ThrowAsync<EntitlementException>();
        e.Client.Requests.Should().BeEmpty();
        e.Entitlements.Recorded.Should().BeEmpty();
    }

    [Theory]
    [InlineData(AiFailure.Timeout)]
    [InlineData(AiFailure.Unavailable)]
    public async Task Generate_WhenProviderFails_ThrowsAndIsNotCharged(AiFailure failure)
    {
        var e = new Env();
        e.Client.Response = new RecommendationAiResponse(null, "test-model", failure);

        var act = () => e.Svc.GenerateAsync(e.Org, e.Actor, e.Input("k3"));

        await act.Should().ThrowAsync<ExternalServiceException>();
        e.Entitlements.Recorded.Should().BeEmpty();
        e.Usage.Rows.Should().BeEmpty();
    }

    [Fact]
    public async Task Generate_WhenProviderRateLimits_ThrowsServiceBusyAndIsNotCharged()
    {
        var e = new Env();
        e.Client.Response = new RecommendationAiResponse(null, "test-model", AiFailure.RateLimited);

        var act = () => e.Svc.GenerateAsync(e.Org, e.Actor, e.Input("k4"));

        await act.Should().ThrowAsync<ServiceBusyException>();
        e.Entitlements.Recorded.Should().BeEmpty();
    }

    [Fact]
    public async Task Generate_WhenOutputIsInvalid_ThrowsAndIsNotCharged()
    {
        var e = new Env();
        e.Client.Response = new RecommendationAiResponse("this is not json at all", "test-model", AiFailure.None);

        var act = () => e.Svc.GenerateAsync(e.Org, e.Actor, e.Input("k5"));

        await act.Should().ThrowAsync<ExternalServiceException>();
        e.Entitlements.Recorded.Should().BeEmpty();
        e.Usage.Rows.Should().BeEmpty();
        e.Client.Requests.Should().HaveCount(2); // one retry, then the failure is reported
    }

    [Fact]
    public async Task Generate_WhenFirstOutputIsUnusable_RetriesOnce_AndChargesOnlyTheUsableResult()
    {
        var e = new Env();
        e.Client.Scripted.Enqueue(new RecommendationAiResponse("{\"title\":\"A\",\"metaDescription\":\"B\",\"notes\":\"extra member\"}", "test-model", AiFailure.None));

        var result = await e.Svc.GenerateAsync(e.Org, e.Actor, e.Input("k5b"));

        result.Title.Should().Be("Fast SEO Audits");
        e.Client.Requests.Should().HaveCount(2);
        e.Entitlements.Recorded.Should().Equal(10);
        e.Usage.Rows.Should().ContainSingle();
    }

    [Fact]
    public async Task Generate_RetryWithTheSameKey_ReturnsTheStoredSuggestionWithoutChargingTwice()
    {
        var e = new Env();

        var first = await e.Svc.GenerateAsync(e.Org, e.Actor, e.Input("same-key"));
        var retry = await e.Svc.GenerateAsync(e.Org, e.Actor, e.Input("same-key"));

        retry.ReusedFromRetry.Should().BeTrue();
        retry.GenerationId.Should().Be(first.GenerationId);
        retry.CreditsUsed.Should().Be(0);
        e.Client.Requests.Should().ContainSingle();
        e.Entitlements.Recorded.Should().ContainSingle();
    }

    [Fact]
    public async Task Generate_ForAPageOfAnotherTenant_ThrowsNotFound()
    {
        var e = new Env();

        var act = () => e.Svc.GenerateAsync(Guid.NewGuid(), e.Actor, e.Input("k6"));

        await act.Should().ThrowAsync<NotFoundException>();
        e.Client.Requests.Should().BeEmpty();
    }

    [Fact]
    public async Task Generate_ForAUrlOutsideTheWebsiteDomain_IsRejectedBeforeTheProviderIsCalled()
    {
        var e = new Env();

        var act = () => e.Svc.GenerateAsync(e.Org, e.Actor, e.Input("k7", "https://evil.example.net/a"));

        await act.Should().ThrowAsync<ValidationException>();
        e.Client.Requests.Should().BeEmpty();
        e.Entitlements.Recorded.Should().BeEmpty();
    }
}

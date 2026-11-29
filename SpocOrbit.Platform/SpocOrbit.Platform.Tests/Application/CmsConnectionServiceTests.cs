using System.Text.Json;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using SpocOrbit.Platform.Application.Cms;
using SpocOrbit.Platform.Application.Configuration;
using SpocOrbit.Platform.Application.Models.Cms;
using SpocOrbit.Platform.Application.Ports.Out;
using SpocOrbit.Platform.Application.Services;
using SpocOrbit.Platform.Domain.Enum;
using SpocOrbit.Platform.Domain.Exceptions;
using SpocOrbit.Platform.Tests.TestSupport;
using Xunit;

namespace SpocOrbit.Platform.Tests.Application;

/// <summary>BE-ON-015: CMS connection management with in-memory fakes: credential references only, tenant/website/provider validation, test result storage, feature switch.</summary>
public sealed class CmsConnectionServiceTests
{
    private sealed class Env
    {
        public readonly Guid Org = Guid.NewGuid();
        public readonly Guid User = Guid.NewGuid();
        public readonly CmsFakeAdapter Adapter = new();
        public readonly CmsFakeConnections Connections = new();
        public readonly CmsFakeAudit Audit = new();
        public readonly CmsFakeSecrets Secrets = new();
        public readonly RecFakeWebsites Sites = new();
        public readonly CmsTestClock Clock = new(new DateTimeOffset(2026, 11, 10, 9, 0, 0, TimeSpan.Zero));
        public readonly CmsOptions Options = new();
        public readonly Guid Site;
        public readonly CmsConnectionService Svc;

        public Env()
        {
            Site = Sites.Seed(Org, "https://example.com");
            Secrets.Values["wp1"] = "user:application-password";
            Svc = new CmsConnectionService(Connections, Audit, Sites, new CmsProviderRegistry(new ICmsProviderAdapter[] { Adapter }), Secrets, new RecFakeEntitlements(), Options, Clock,
                NullLogger<CmsConnectionService>.Instance);
        }

        public CreateCmsConnectionInput Input(string provider = "WordPress", string site = "https://example.com/", string credentialRef = "wp1") =>
            new(Site, provider, "Main", site, credentialRef);
    }

    [Fact]
    public async Task Create_StoresOnlyTheCredentialReference_AndNeverReturnsTheSecret()
    {
        var e = new Env();

        var dto = await e.Svc.CreateAsync(e.Org, e.User, e.Input());

        var row = e.Connections.Rows.Single();
        row.CredentialRef.Should().Be("wp1");
        row.SiteIdentifier.Should().Be("https://example.com");
        row.Status.Should().Be(nameof(CmsConnectionStatus.Pending));
        typeof(CmsConnectionDto).GetProperties().Select(p => p.Name).Should().NotContain(n => n.Contains("Credential") || n.Contains("Secret") || n.Contains("Password"));
        JsonSerializer.Serialize(dto).Should().NotContain("application-password");
        e.Audit.Entries.Should().ContainSingle(a => a.Action == CmsAuditActions.ConnectionCreated && a.UserId == e.User);
    }

    [Fact]
    public async Task Create_WithUnknownCredentialReference_IsRejected()
    {
        var e = new Env();

        var act = () => e.Svc.CreateAsync(e.Org, e.User, e.Input(credentialRef: "missing"));

        await act.Should().ThrowAsync<ValidationException>();
        e.Connections.Rows.Should().BeEmpty();
    }

    [Fact]
    public async Task Create_ForSiteOnAnotherDomainOrUnsupportedProvider_IsRejected()
    {
        var e = new Env();

        var otherDomain = () => e.Svc.CreateAsync(e.Org, e.User, e.Input(site: "https://attacker.example.net"));
        var unsupported = () => e.Svc.CreateAsync(e.Org, e.User, e.Input(provider: "Shopify"));

        await otherDomain.Should().ThrowAsync<ValidationException>();
        await unsupported.Should().ThrowAsync<ValidationException>();
        e.Connections.Rows.Should().BeEmpty();
    }

    [Fact]
    public async Task Create_ForAnotherTenantsWebsite_IsNotFound()
    {
        var e = new Env();

        var act = () => e.Svc.CreateAsync(Guid.NewGuid(), e.User, e.Input());

        await act.Should().ThrowAsync<NotFoundException>();
    }

    [Fact]
    public async Task Test_StoresResultAndTimestamp_ForSuccessAndFailure()
    {
        var e = new Env();
        var created = await e.Svc.CreateAsync(e.Org, e.User, e.Input());

        var ok = await e.Svc.TestAsync(e.Org, e.User, e.Site, created.Id);
        ok.Status.Should().Be(nameof(CmsConnectionStatus.Connected));
        ok.LastTestedAt.Should().Be(e.Clock.UtcNow);
        ok.LastSuccessfulAt.Should().Be(e.Clock.UtcNow);

        e.Adapter.TestResult = CmsOperationResult.Fail(CmsErrorKind.AuthenticationFailed, "The CMS rejected the credentials (401).");
        var failed = await e.Svc.TestAsync(e.Org, e.User, e.Site, created.Id);
        failed.Status.Should().Be(nameof(CmsConnectionStatus.Failed));
        failed.LastTestMessage.Should().Contain("rejected the credentials");
        failed.LastSuccessfulAt.Should().Be(e.Clock.UtcNow, "the last successful time is kept");
        e.Audit.Entries.Count(a => a.Action == CmsAuditActions.ConnectionTested).Should().Be(2);
    }

    [Fact]
    public async Task Get_ForAnotherTenant_IsNotFound()
    {
        var e = new Env();
        var created = await e.Svc.CreateAsync(e.Org, e.User, e.Input());

        var act = () => e.Svc.GetAsync(Guid.NewGuid(), e.Site, created.Id);

        await act.Should().ThrowAsync<NotFoundException>();
    }

    [Fact]
    public async Task AnyOperation_WhenTheFeatureIsDisabled_IsForbidden()
    {
        var e = new Env();
        e.Options.Enabled = false;

        var act = () => e.Svc.ListAsync(e.Org, e.Site);

        await act.Should().ThrowAsync<ForbiddenException>();
    }
}

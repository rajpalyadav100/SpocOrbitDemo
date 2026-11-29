using SpocOrbit.Platform.Application.Models.Billing;
using SpocOrbit.Platform.Application.Models.Websites;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Application.Ports.Out;
using SpocOrbit.Platform.Application.Services;
using SpocOrbit.Platform.Domain.Entities.Websites;
using SpocOrbit.Platform.Domain.Enum;
using SpocOrbit.Platform.Domain.Exceptions;
using FluentAssertions;
using Xunit;

namespace SpocOrbit.Platform.Tests.Application;

/// <summary>
/// Unit tests for DG-WEB-001 website management using in-memory fakes (no database).
/// Endpoint/authorization integration and true DB uniqueness are covered by integration tests
/// (require SQL Server — see notes).
/// </summary>
public sealed class WebsiteServiceTests
{
    private static (WebsiteService svc, FakeWebsiteRepo repo, FakeEntitlements ent) Build(long? limit = 10)
    {
        var repo = new FakeWebsiteRepo();
        var ent = new FakeEntitlements(limit);
        return (new WebsiteService(repo, ent), repo, ent);
    }

    // ---- URL validation ----

    [Theory]
    [InlineData("https://example.com", "https://example.com")]
    [InlineData("https://example.com/", "https://example.com")]
    [InlineData("  https://Example.com/path  ", "https://example.com/path")] // GAP-13: System.Uri lowercases the host; url_key is case-insensitive (V006)
    public void NormalizeUrl_ValidHttps_Normalized(string input, string expected)
        => WebsiteService.NormalizeUrl(input).Should().Be(expected);

    [Theory]
    [InlineData("http://example.com")]      // not https
    [InlineData("ftp://example.com")]       // wrong scheme
    [InlineData("example.com")]             // not absolute
    [InlineData("https://localhost")]       // no dot in host
    [InlineData("")]                        // empty
    [InlineData("not a url")]
    public void NormalizeUrl_Invalid_Throws(string input)
    {
        var act = () => WebsiteService.NormalizeUrl(input);
        act.Should().Throw<ValidationException>();
    }

    // ---- create ----

    [Fact]
    public async Task Create_ValidHttps_Succeeds_AndRecordsUsage()
    {
        var (svc, repo, ent) = Build();
        var org = Guid.NewGuid();
        var w = await svc.CreateAsync(org, new CreateWebsiteInput("Acme", "https://acme.com"));
        w.Url.Should().Be("https://acme.com");
        w.Status.Should().Be("Active");
        w.VerificationStatus.Should().Be("Pending");
        repo.Items.Should().ContainSingle();
        ent.Recorded.Should().Contain(("max_websites", 1));
    }

    [Fact]
    public async Task Create_InvalidUrl_Throws_AndDoesNotPersist()
    {
        var (svc, repo, _) = Build();
        var act = () => svc.CreateAsync(Guid.NewGuid(), new CreateWebsiteInput("Acme", "http://acme.com"));
        await act.Should().ThrowAsync<ValidationException>();
        repo.Items.Should().BeEmpty();
    }

    [Fact]
    public async Task Create_DuplicateUrlSameOrg_Throws()
    {
        var (svc, _, _) = Build();
        var org = Guid.NewGuid();
        await svc.CreateAsync(org, new CreateWebsiteInput("A", "https://acme.com"));
        var act = () => svc.CreateAsync(org, new CreateWebsiteInput("B", "https://acme.com/"));
        await act.Should().ThrowAsync<ConflictException>();
    }

    [Fact]
    public async Task Create_OverPlanLimit_ThrowsEntitlement()
    {
        var (svc, _, _) = Build(limit: 1);
        var org = Guid.NewGuid();
        await svc.CreateAsync(org, new CreateWebsiteInput("A", "https://a.com"));
        var act = () => svc.CreateAsync(org, new CreateWebsiteInput("B", "https://b.com"));
        await act.Should().ThrowAsync<EntitlementException>();
    }

    // ---- tenant isolation ----

    [Fact]
    public async Task Get_OtherTenant_NotFound()
    {
        var (svc, _, _) = Build();
        var orgA = Guid.NewGuid();
        var orgB = Guid.NewGuid();
        var w = await svc.CreateAsync(orgA, new CreateWebsiteInput("A", "https://a.com"));

        // org B cannot read org A's website.
        var act = () => svc.GetAsync(orgB, w.Id);
        await act.Should().ThrowAsync<NotFoundException>();
        (await svc.ListAsync(orgB, false)).Should().BeEmpty();
    }

    [Fact]
    public async Task Archive_MarksArchived_AndFreesUsage()
    {
        var (svc, repo, ent) = Build();
        var org = Guid.NewGuid();
        var w = await svc.CreateAsync(org, new CreateWebsiteInput("A", "https://a.com"));
        await svc.ArchiveAsync(org, w.Id);
        repo.Items.Single().Status.Should().Be((int)WebsiteStatus.Archived);
        ent.Recorded.Should().Contain(("max_websites", -1));
        (await svc.ListAsync(org, includeArchived: false)).Should().BeEmpty();
        (await svc.ListAsync(org, includeArchived: true)).Should().ContainSingle();
    }

    // ---- fakes ----

    private sealed class FakeEntitlements : IEntitlementService
    {
        private readonly long? _limit;
        public readonly List<(string Feature, long Delta)> Recorded = new();
        private readonly Dictionary<Guid, long> _used = new();
        public FakeEntitlements(long? limit) => _limit = limit;

        public Task<bool> IsFeatureEnabledAsync(Guid org, string feature, CancellationToken ct = default) => Task.FromResult(true);
        public Task EnsureWithinLimitAsync(Guid org, string feature, long increment = 1, CancellationToken ct = default)
        {
            _used.TryGetValue(org, out var used);
            if (_limit is { } l && used + increment > l)
                throw new EntitlementException(feature, l, used, "limit");
            return Task.CompletedTask;
        }
        public Task RecordUsageAsync(Guid org, string feature, long delta, Guid? actor = null, string? note = null, CancellationToken ct = default)
        {
            _used.TryGetValue(org, out var used);
            _used[org] = used + delta;
            Recorded.Add((feature, delta));
            return Task.CompletedTask;
        }
        public Task<UsageSnapshot> GetSnapshotAsync(Guid org, CancellationToken ct = default)
            => Task.FromResult(new UsageSnapshot(org, System.Array.Empty<UsageItem>()));
    }

    private sealed class FakeWebsiteRepo : IWebsiteRepository
    {
        public readonly List<WebsiteRow> Items = new();

        public Task AddAsync(Website website, CancellationToken ct = default)
        {
            Items.Add(new WebsiteRow
            {
                Id = website.Id, OrganizationId = website.OrganizationId, Name = website.Name, Url = website.Url,
                Status = (int)website.Status, VerificationStatus = (int)website.VerificationStatus,
                CreatedAt = DateTimeOffset.UtcNow, UpdatedAt = DateTimeOffset.UtcNow
            });
            return Task.CompletedTask;
        }
        public Task<IReadOnlyList<WebsiteRow>> ListAsync(Guid org, bool includeArchived, CancellationToken ct = default)
            => Task.FromResult<IReadOnlyList<WebsiteRow>>(Items
                .Where(w => w.OrganizationId == org && (includeArchived || w.Status != (int)WebsiteStatus.Archived)).ToList());
        public Task<WebsiteRow?> GetAsync(Guid org, Guid id, CancellationToken ct = default)
            => Task.FromResult(Items.FirstOrDefault(w => w.OrganizationId == org && w.Id == id));
        public Task<bool> UrlExistsAsync(Guid org, string url, Guid? exclude, CancellationToken ct = default)
            => Task.FromResult(Items.Any(w => w.OrganizationId == org
                && string.Equals(w.Url, url, StringComparison.OrdinalIgnoreCase) && w.Id != exclude));
        public Task UpdateAsync(Guid org, Guid id, string name, string url, int status, int verification, CancellationToken ct = default)
        {
            var w = Items.First(x => x.OrganizationId == org && x.Id == id);
            w.Name = name; w.Url = url; w.Status = status; w.VerificationStatus = verification; w.UpdatedAt = DateTimeOffset.UtcNow;
            return Task.CompletedTask;
        }
        public Task UpdateVerificationStatusAsync(Guid org, Guid id, int verificationStatus, CancellationToken ct = default)
        {
            var w = Items.FirstOrDefault(x => x.OrganizationId == org && x.Id == id);
            if (w is not null) { w.VerificationStatus = verificationStatus; w.UpdatedAt = DateTimeOffset.UtcNow; }
            return Task.CompletedTask;
        }
        public Task UpdateRenderModeAsync(Guid org, Guid id, int renderMode, CancellationToken ct = default)
        {
            var w = Items.FirstOrDefault(x => x.OrganizationId == org && x.Id == id);
            if (w is not null) { w.RenderMode = renderMode; w.UpdatedAt = DateTimeOffset.UtcNow; }
            return Task.CompletedTask;
        }
        public Task<int> CountActiveAsync(Guid org, CancellationToken ct = default)
            => Task.FromResult(Items.Count(w => w.OrganizationId == org && w.Status != (int)WebsiteStatus.Archived));
        public Task DeleteAsync(Guid org, Guid id, CancellationToken ct = default)
        {
            Items.RemoveAll(w => w.OrganizationId == org && w.Id == id);
            return Task.CompletedTask;
        }
    }
}

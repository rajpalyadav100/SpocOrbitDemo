using SpocOrbit.Platform.Application.Models.Websites;
using SpocOrbit.Platform.Application.Ports.Out;
using SpocOrbit.Platform.Application.Services;
using SpocOrbit.Platform.Domain.Abstractions;
using SpocOrbit.Platform.Domain.Entities.Websites;
using SpocOrbit.Platform.Domain.Enum;
using SpocOrbit.Platform.Domain.Exceptions;
using FluentAssertions;
using Xunit;

namespace SpocOrbit.Platform.Tests.Application;

/// <summary>
/// Unit tests for DG-WEB-002 ownership verification using in-memory fakes (no network, no DB).
/// The real HTTP fetch (SSRF-guarded) and DB persistence are covered by integration tests
/// (require network + SQL Server — see notes).
/// </summary>
public sealed class WebsiteVerificationServiceTests
{
    private static readonly Guid Org = Guid.NewGuid();

    private static (WebsiteVerificationService svc, FakeWebsites web, FakeVerifs verifs, FakeVerifier verifier, MutableClock clock, Guid siteId)
        Build(string url = "https://acme.com")
    {
        var web = new FakeWebsites();
        var siteId = web.Seed(Org, url);
        var verifs = new FakeVerifs();
        var verifier = new FakeVerifier();
        var clock = new MutableClock(new DateTimeOffset(2026, 8, 21, 0, 0, 0, TimeSpan.Zero));
        var svc = new WebsiteVerificationService(web, verifs, verifier, new Sha256TokenGen(), clock);
        return (svc, web, verifs, verifier, clock, siteId);
    }

    [Fact]
    public async Task Verify_WithValidToken_Succeeds()
    {
        var (svc, web, _, verifier, _, siteId) = Build();
        var challenge = await svc.IssueTokenAsync(Org, siteId);
        verifier.Tokens = new[] { challenge.Token };                 // owner published the tag

        var status = await svc.VerifyAsync(Org, siteId, null);

        status.WebsiteVerificationStatus.Should().Be("Verified");
        web.Get(siteId).VerificationStatus.Should().Be((int)WebsiteVerificationStatus.Verified);
    }

    [Fact]
    public async Task Verify_WithMissingOrWrongToken_Fails_AndCountsAttempt()
    {
        var (svc, web, verifs, verifier, _, siteId) = Build();
        await svc.IssueTokenAsync(Org, siteId);
        verifier.Tokens = new[] { "some-other-value" };

        var act = () => svc.VerifyAsync(Org, siteId, null);
        await act.Should().ThrowAsync<ValidationException>();

        web.Get(siteId).VerificationStatus.Should().Be((int)WebsiteVerificationStatus.Failed);
        verifs.Attempts[siteId].Should().Be(1);
    }

    [Fact]
    public async Task Verify_ExpiredToken_Fails()
    {
        var (svc, _, _, verifier, clock, siteId) = Build();
        var challenge = await svc.IssueTokenAsync(Org, siteId);
        verifier.Tokens = new[] { challenge.Token };
        clock.Now = clock.Now.AddDays(8); // token lifetime is 7 days

        var act = () => svc.VerifyAsync(Org, siteId, null);
        await act.Should().ThrowAsync<ValidationException>();
    }

    [Fact]
    public async Task Verify_FetchError_ReportsFriendlyError()
    {
        var (svc, _, _, verifier, _, siteId) = Build();
        await svc.IssueTokenAsync(Org, siteId);
        verifier.Throw = new InvalidOperationException("unreachable");

        var act = () => svc.VerifyAsync(Org, siteId, null);
        await act.Should().ThrowAsync<ValidationException>();
    }

    [Fact]
    public async Task Verify_OtherTenant_NotFound()
    {
        var (svc, _, _, _, _, siteId) = Build();
        await svc.IssueTokenAsync(Org, siteId);
        var act = () => svc.VerifyAsync(Guid.NewGuid(), siteId, null); // different org
        await act.Should().ThrowAsync<NotFoundException>();
    }

    [Fact]
    public async Task EnsureVerified_Unverified_Throws()
    {
        var (svc, _, _, _, _, siteId) = Build();
        var act = () => svc.EnsureVerifiedAsync(Org, siteId);
        await act.Should().ThrowAsync<ForbiddenException>();
    }

    [Fact]
    public async Task Revoke_SetsChallengeRevoked()
    {
        var (svc, _, verifs, _, _, siteId) = Build();
        await svc.IssueTokenAsync(Org, siteId);
        await svc.RevokeAsync(Org, siteId);
        verifs.Status[siteId].Should().Be((int)VerificationChallengeStatus.Revoked);
    }

    // ---- fakes ----

    private sealed class Sha256TokenGen : ITokenGenerator
    {
        public (string Raw, string Hash) CreateToken() { var raw = Guid.NewGuid().ToString("N"); return (raw, Hash(raw)); }
        public string Hash(string raw)
        {
            var bytes = System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(raw));
            return Convert.ToHexString(bytes);
        }
    }

    private sealed class MutableClock : IClock
    {
        public MutableClock(DateTimeOffset now) => Now = now;
        public DateTimeOffset Now;
        public DateTimeOffset UtcNow => Now;
    }

    private sealed class FakeVerifier : IWebsiteVerifier
    {
        public string[] Tokens = System.Array.Empty<string>();
        public Exception? Throw;
        public Task<IReadOnlyList<string>> FindTokensAsync(string url, string metaName, CancellationToken ct = default)
        {
            if (Throw is not null) throw Throw;
            return Task.FromResult<IReadOnlyList<string>>(Tokens.ToList());
        }
    }

    private sealed class FakeWebsites : IWebsiteRepository
    {
        private readonly Dictionary<Guid, WebsiteRow> _rows = new();
        public Guid Seed(Guid org, string url)
        {
            var id = Guid.NewGuid();
            _rows[id] = new WebsiteRow { Id = id, OrganizationId = org, Name = "Site", Url = url,
                Status = 0, VerificationStatus = (int)WebsiteVerificationStatus.Pending,
                CreatedAt = DateTimeOffset.UtcNow, UpdatedAt = DateTimeOffset.UtcNow };
            return id;
        }
        public WebsiteRow Get(Guid id) => _rows[id];

        public Task<WebsiteRow?> GetAsync(Guid org, Guid id, CancellationToken ct = default)
            => Task.FromResult(_rows.TryGetValue(id, out var r) && r.OrganizationId == org ? r : null);
        public Task UpdateVerificationStatusAsync(Guid org, Guid id, int verificationStatus, CancellationToken ct = default)
        { if (_rows.TryGetValue(id, out var r) && r.OrganizationId == org) r.VerificationStatus = verificationStatus; return Task.CompletedTask; }
        public Task UpdateRenderModeAsync(Guid o, Guid i, int r, CancellationToken ct = default) => Task.CompletedTask;

        // Unused here:
        public Task AddAsync(Website website, CancellationToken ct = default) => Task.CompletedTask;
        public Task<IReadOnlyList<WebsiteRow>> ListAsync(Guid org, bool includeArchived, CancellationToken ct = default)
            => Task.FromResult<IReadOnlyList<WebsiteRow>>(System.Array.Empty<WebsiteRow>());
        public Task<bool> UrlExistsAsync(Guid org, string url, Guid? exclude, CancellationToken ct = default) => Task.FromResult(false);
        public Task UpdateAsync(Guid org, Guid id, string name, string url, int status, int verification, CancellationToken ct = default) => Task.CompletedTask;
        public Task<int> CountActiveAsync(Guid org, CancellationToken ct = default) => Task.FromResult(0);
        public Task DeleteAsync(Guid org, Guid id, CancellationToken ct = default) => Task.CompletedTask;
    }

    private sealed class FakeVerifs : IWebsiteVerificationRepository
    {
        private readonly Dictionary<Guid, WebsiteVerificationRow> _rows = new();
        public readonly Dictionary<Guid, int> Attempts = new();
        public readonly Dictionary<Guid, int> Status = new();

        public Task<WebsiteVerificationRow?> GetAsync(Guid websiteId, CancellationToken ct = default)
            => Task.FromResult(_rows.TryGetValue(websiteId, out var r) ? r : null);
        public Task UpsertAsync(Guid websiteId, Guid org, int method, string tokenHash, int status, DateTimeOffset expiresAt, CancellationToken ct = default)
        {
            _rows[websiteId] = new WebsiteVerificationRow { WebsiteId = websiteId, OrganizationId = org, Method = method,
                TokenHash = tokenHash, Status = status, Attempts = 0, ExpiresAt = expiresAt };
            Attempts[websiteId] = 0; Status[websiteId] = status;
            return Task.CompletedTask;
        }
        public Task SetStatusAsync(Guid websiteId, int status, DateTimeOffset? verifiedAt, CancellationToken ct = default)
        { if (_rows.TryGetValue(websiteId, out var r)) { r.Status = status; r.VerifiedAt = verifiedAt; } Status[websiteId] = status; return Task.CompletedTask; }
        public Task IncrementAttemptAsync(Guid websiteId, DateTimeOffset attemptedAt, CancellationToken ct = default)
        { Attempts[websiteId] = Attempts.GetValueOrDefault(websiteId) + 1; if (_rows.TryGetValue(websiteId, out var r)) r.Attempts = Attempts[websiteId]; return Task.CompletedTask; }
        public Task AddAuditAsync(Guid websiteId, Guid org, int outcome, string? detail, Guid? actor, CancellationToken ct = default) => Task.CompletedTask;
    }
}

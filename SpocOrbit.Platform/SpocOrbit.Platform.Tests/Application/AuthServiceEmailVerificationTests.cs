using FluentAssertions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using SpocOrbit.Platform.Application.Behaviours;
using SpocOrbit.Platform.Application.Commands.CreateWebsite;
using SpocOrbit.Platform.Application.Commands.VerifyEmail;
using SpocOrbit.Platform.Application.Queries.ListWebsites;
using SpocOrbit.Platform.Application.Configuration;
using SpocOrbit.Platform.Application.Models.Auth;
using SpocOrbit.Platform.Application.Models.Organizations;
using SpocOrbit.Platform.Application.Ports.Out;
using SpocOrbit.Platform.Application.Services;
using SpocOrbit.Platform.Domain.Abstractions;
using SpocOrbit.Platform.Domain.Constants;
using SpocOrbit.Platform.Domain.Entities.Identity;
using SpocOrbit.Platform.Domain.Enum;
using SpocOrbit.Platform.Domain.Exceptions;
using SpocOrbit.Platform.Infrastructure.Common.Security;
using Xunit;

namespace SpocOrbit.Platform.Tests.Application;

/// <summary>AUTH-002: registration integration, verify, resend and the verified-email access policy. In-memory fakes with the real token
/// generator; no DB or mail provider. The transactional single-use guard itself lives in SQL (EmailVerificationTokenRepository).</summary>
public sealed class AuthServiceEmailVerificationTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 21, 10, 0, 0, TimeSpan.Zero);

    private readonly TokenGenerator _tokens = new();
    private readonly FakeUsers _users = new();
    private readonly FakeVerificationTokens _verifications;
    private readonly FakeEmail _email = new();
    private readonly ListLogger _logger = new();
    private readonly FixedClock _clock = new();
    private readonly FakeExternalLogins _externalLogins = new();
    private readonly User _pending;

    public AuthServiceEmailVerificationTests()
    {
        _verifications = new FakeVerificationTokens(_users);
        _pending = new User { Email = "rajpal@example.com", NormalizedEmail = "RAJPAL@EXAMPLE.COM", DisplayName = "Rajpal", Status = UserStatus.PendingVerification };
        _users.Add(_pending);
    }

    private AuthService Service() =>
        new(_users, new FakeOrgs(), new FakeRefreshTokens(), null!, _externalLogins, new Pbkdf2PasswordHasher(), new FakeJwt(), _tokens, _clock,
            Options.Create(new AuthServiceOptions { FrontendUrl = "https://app.example.com/" }),
            _email, new EmailOptions(), _logger, _verifications);

    private string RawTokenFromEmail() =>
        Uri.UnescapeDataString(_email.Sent.Last().TextBody.Split("token=")[1].Split('\n')[0].Trim());

    private async Task<string> IssueTokenAsync()
    {
        await Service().ResendVerificationAsync(_pending.Email);
        return RawTokenFromEmail();
    }

    // ---------------- registration ----------------

    [Fact]
    public async Task Register_NewAccount_IsPending_StoresOnlyTheHash_AndSendsVerificationEmail()
    {
        var result = await Service().RegisterAsync(new RegisterRequest("Asha", "asha@example.com", "Acme", "Password123!"), null);

        var user = (await _users.GetByEmailAsync("ASHA@EXAMPLE.COM"))!;
        var token = _verifications.Tokens.Should().ContainSingle().Subject;
        var mail = _email.Sent.Should().ContainSingle().Subject;
        var raw = RawTokenFromEmail();

        user.Status.Should().Be(UserStatus.PendingVerification);
        result.User.EmailVerified.Should().BeFalse();
        mail.HtmlBody.Should().Contain("https://app.example.com/verify-email?token=").And.Contain("24 hours").And.Contain("Verify My Email")
            .And.Contain("Connect Marketing. Accelerate Growth.");
        token.TokenHash.Should().Be(_tokens.Hash(raw)).And.NotBe(raw);
        token.ExpiresAt.Should().Be(Now.AddHours(24));
    }

    [Fact]
    public async Task Register_EmailDeliveryFails_StillCreatesAccount_AndLogsNoAddressOrToken()
    {
        _email.Fail = true;

        await Service().Invoking(s => s.RegisterAsync(new RegisterRequest("Asha", "asha@example.com", "Acme", "Password123!"), null)).Should().NotThrowAsync();

        (await _users.GetByEmailAsync("ASHA@EXAMPLE.COM")).Should().NotBeNull();
        _logger.Messages.Should().NotContain(m => m.Contains("asha@example.com", StringComparison.OrdinalIgnoreCase) || m.Contains("token="));
    }

    // ---------------- verify ----------------

    [Fact]
    public async Task VerifyEmail_ValidToken_MarksAccountVerifiedWithTimestamp_AndConsumesToken()
    {
        var raw = await IssueTokenAsync();

        var result = await Service().VerifyEmailAsync(raw);

        result.Status.Should().Be(EmailVerificationResult.Verified);
        _pending.Status.Should().Be(UserStatus.Active);
        _pending.EmailVerifiedAt.Should().Be(Now);
        _verifications.Tokens.Single().UsedAt.Should().Be(Now);
    }

    [Fact]
    public async Task GetProfile_AfterVerification_ReturnsStoredVerificationTimeAndActiveStatus()
    {
        var pending = await Service().GetProfileAsync(_pending.Id, Guid.NewGuid());
        pending.AccountStatus.Should().Be(AccountStatuses.PendingVerification);
        pending.EmailVerifiedAt.Should().BeNull();

        await Service().VerifyEmailAsync(await IssueTokenAsync());
        var profile = await Service().GetProfileAsync(_pending.Id, Guid.NewGuid());

        profile.EmailVerified.Should().BeTrue();
        profile.EmailVerifiedAt.Should().Be(Now);
        profile.AccountStatus.Should().Be(AccountStatuses.Active);
    }

    [Theory]
    [InlineData("invalid", EmailVerificationErrorCodes.TokenInvalid)]
    [InlineData("expired", EmailVerificationErrorCodes.TokenExpired)]
    [InlineData("superseded", EmailVerificationErrorCodes.TokenUsed)]
    public async Task VerifyEmail_UnusableToken_ReturnsSafeCode_AndLeavesAccountPending(string state, string expectedCode)
    {
        var raw = state == "invalid" ? "not-a-real-token" : await IssueTokenAsync();
        if (state == "expired") _clock.Advance(TimeSpan.FromHours(25));
        if (state == "superseded")
        {
            _clock.Advance(TimeSpan.FromMinutes(2));
            await IssueTokenAsync(); // resend invalidates the earlier link
        }

        var ex = await Service().Invoking(s => s.VerifyEmailAsync(raw)).Should().ThrowAsync<ValidationException>();

        ex.Which.Errors["code"].Should().Equal(expectedCode);
        _pending.Status.Should().Be(UserStatus.PendingVerification);
    }

    [Fact]
    public async Task VerifyEmail_AlreadyVerifiedAccount_ReturnsAlreadyVerified_WithoutTouchingTheToken()
    {
        var raw = await IssueTokenAsync();
        _pending.Status = UserStatus.Active;

        var result = await Service().VerifyEmailAsync(raw);

        result.Status.Should().Be(EmailVerificationResult.AlreadyVerified);
        _verifications.Tokens.Single().UsedAt.Should().BeNull();
    }

    [Fact]
    public async Task VerifyEmail_ConcurrentRequestsWithOneToken_ConsumeItExactlyOnce()
    {
        var raw = await IssueTokenAsync();

        var results = await Task.WhenAll(Enumerable.Range(0, 2).Select(_ => Task.Run(() => Service().VerifyEmailAsync(raw))));

        results.Select(r => r.Status).Should().BeEquivalentTo(new[] { EmailVerificationResult.Verified, EmailVerificationResult.AlreadyVerified });
        _verifications.ConsumeWins.Should().Be(1);
    }

    [Fact]
    public void VerifyEmailValidator_MalformedToken_IsRejected()
    {
        new VerifyEmailRequestValidator().Validate(new VerifyEmailRequest { Token = "bad token<>" }).IsValid.Should().BeFalse();
    }

    // ---------------- resend ----------------

    [Fact]
    public async Task ResendVerification_WithinCooldown_SendsNothing_ThenAfterCooldownSendsNewLink()
    {
        await IssueTokenAsync();
        _clock.Advance(TimeSpan.FromSeconds(30));

        await Service().ResendVerificationAsync(_pending.Email);
        _email.Sent.Should().HaveCount(1);

        _clock.Advance(TimeSpan.FromSeconds(31));
        await Service().ResendVerificationAsync(_pending.Email);
        _email.Sent.Should().HaveCount(2);
    }

    [Fact]
    public async Task ResendVerification_RollingWindowLimitReached_SendsNothing()
    {
        for (var i = 0; i < 5; i++)
        {
            await Service().ResendVerificationAsync(_pending.Email);
            _clock.Advance(TimeSpan.FromMinutes(2));
        }

        await Service().ResendVerificationAsync(_pending.Email);

        _email.Sent.Should().HaveCount(5);
    }

    [Theory]
    [InlineData("nobody@example.com", UserStatus.PendingVerification)]
    [InlineData("rajpal@example.com", UserStatus.Active)]
    public async Task ResendVerification_UnknownOrVerifiedEmail_CompletesSilently_WithoutTokenOrEmail(string email, UserStatus status)
    {
        _pending.Status = status;

        await Service().Invoking(s => s.ResendVerificationAsync(email)).Should().NotThrowAsync();

        _verifications.Tokens.Should().BeEmpty();
        _email.Sent.Should().BeEmpty();
    }

    // ---------------- OAuth decision ----------------

    [Fact]
    public async Task ExternalLogin_MatchingPendingAccount_BecomesVerified()
    {
        var result = await Service().ExternalLoginAsync(new ExternalUserInfo(AuthProvider.Google, "google-1", _pending.Email, "Rajpal"), null);

        _pending.Status.Should().Be(UserStatus.Active);
        _pending.EmailVerifiedAt.Should().Be(Now);
        result.User.EmailVerified.Should().BeTrue();
    }

    // ---------------- access policy ----------------

    [Fact]
    public async Task VerifiedEmailBehaviour_PendingUserOnRestrictedRequest_IsBlocked()
    {
        var behaviour = new VerifiedEmailBehaviour<CreateWebsiteRequest, string>(new FakeCurrentUser(_pending.Id), Service());

        await behaviour.Invoking(b => b.Handle(new CreateWebsiteRequest(), () => Task.FromResult("ok"), default))
            .Should().ThrowAsync<EmailVerificationRequiredException>();
    }

    [Fact]
    public async Task VerifiedEmailBehaviour_VerifiedUserOrUnrestrictedRequest_IsAllowed()
    {
        var unrestricted = new VerifiedEmailBehaviour<ListWebsitesRequest, string>(new FakeCurrentUser(_pending.Id), Service());
        (await unrestricted.Handle(new ListWebsitesRequest(), () => Task.FromResult("ok"), default)).Should().Be("ok");

        _pending.Status = UserStatus.Active; // takes effect immediately: the behaviour reads the stored status, not the JWT
        var restricted = new VerifiedEmailBehaviour<CreateWebsiteRequest, string>(new FakeCurrentUser(_pending.Id), Service());
        (await restricted.Handle(new CreateWebsiteRequest(), () => Task.FromResult("ok"), default)).Should().Be("ok");
    }

    // ---------------- fakes ----------------

    private sealed class FixedClock : IClock
    {
        private DateTimeOffset _now = Now;
        public DateTimeOffset UtcNow => _now;
        public void Advance(TimeSpan by) => _now = _now.Add(by);
    }

    private sealed class FakeUsers : IUserRepository
    {
        private readonly object _gate = new();
        private readonly List<User> _rows = new();
        public void Add(User u) { lock (_gate) _rows.Add(u); }
        public Task<User?> GetByIdAsync(Guid id, CancellationToken ct = default) { lock (_gate) return Task.FromResult(_rows.FirstOrDefault(u => u.Id == id)); }
        public Task<User?> GetByEmailAsync(string normalizedEmail, CancellationToken ct = default) { lock (_gate) return Task.FromResult(_rows.FirstOrDefault(u => u.NormalizedEmail == normalizedEmail)); }
        public Task AddAsync(User user, CancellationToken ct = default) { Add(user); return Task.CompletedTask; }
        public Task UpdatePasswordAsync(Guid userId, string passwordHash, CancellationToken ct = default) => Task.CompletedTask;
        public Task<IReadOnlyList<string>> GetRolesAsync(Guid userId, Guid organizationId, CancellationToken ct = default) => Task.FromResult<IReadOnlyList<string>>(new[] { "Owner" });
        public Task<Guid> GetPrimaryOrganizationIdAsync(Guid userId, CancellationToken ct = default) => Task.FromResult(Guid.Empty);

        /// <summary>Mirrors the SQL contract: only PendingVerification moves to Active.</summary>
        public Task<bool> MarkEmailVerifiedAsync(Guid userId, DateTimeOffset now, CancellationToken ct = default)
        {
            lock (_gate)
            {
                var u = _rows.Single(x => x.Id == userId);
                if (u.Status != UserStatus.PendingVerification) return Task.FromResult(false);
                u.Status = UserStatus.Active;
                u.EmailVerifiedAt = now;
                return Task.FromResult(true);
            }
        }
    }

    /// <summary>Mirrors the SQL contract: consuming the token and verifying the user is one atomic step; only the winner sees true.</summary>
    private sealed class FakeVerificationTokens : IEmailVerificationTokenRepository
    {
        private readonly object _gate = new();
        private readonly FakeUsers _users;
        public readonly List<EmailVerificationToken> Tokens = new();
        public int ConsumeWins;

        public FakeVerificationTokens(FakeUsers users) => _users = users;

        public Task AddAsync(EmailVerificationToken token, CancellationToken ct = default) { lock (_gate) Tokens.Add(token); return Task.CompletedTask; }
        public Task<EmailVerificationToken?> GetByHashAsync(string tokenHash, CancellationToken ct = default) { lock (_gate) return Task.FromResult(Tokens.FirstOrDefault(x => x.TokenHash == tokenHash)); }

        public Task InvalidateActiveForUserAsync(Guid userId, DateTimeOffset now, CancellationToken ct = default)
        {
            lock (_gate) foreach (var t in Tokens.Where(x => x.UserId == userId && x.UsedAt is null)) t.UsedAt = now;
            return Task.CompletedTask;
        }

        public Task<int> CountCreatedSinceAsync(Guid userId, DateTimeOffset since, CancellationToken ct = default)
        {
            lock (_gate) return Task.FromResult(Tokens.Count(x => x.UserId == userId && x.CreatedAt >= since));
        }

        public async Task<bool> ConsumeAndVerifyAsync(Guid tokenId, Guid userId, DateTimeOffset now, CancellationToken ct = default)
        {
            lock (_gate)
            {
                var t = Tokens.Single(x => x.Id == tokenId);
                if (t.UserId != userId || t.UsedAt is not null || t.ExpiresAt <= now) return false;
                foreach (var x in Tokens.Where(x => x.UserId == userId && x.UsedAt is null)) x.UsedAt = now;
                ConsumeWins++;
            }
            return await _users.MarkEmailVerifiedAsync(userId, now, ct);
        }
    }

    private sealed class FakeOrgs : IOrganizationRepository
    {
        public Task AddAsync(Organization organization, CancellationToken ct = default) => Task.CompletedTask;
        public Task AddMemberAsync(OrganizationUser membership, CancellationToken ct = default) => Task.CompletedTask;
        public Task<Organization?> GetByIdAsync(Guid id, CancellationToken ct = default) => Task.FromResult<Organization?>(null);
        public Task<IReadOnlyList<OrganizationListRow>> ListForUserAsync(Guid userId, CancellationToken ct = default) => Task.FromResult<IReadOnlyList<OrganizationListRow>>(Array.Empty<OrganizationListRow>());
        public Task<int?> GetMemberRoleAsync(Guid organizationId, Guid userId, CancellationToken ct = default) => Task.FromResult<int?>(null);
        public Task<IReadOnlyList<MemberRow>> GetMembersAsync(Guid organizationId, CancellationToken ct = default) => Task.FromResult<IReadOnlyList<MemberRow>>(Array.Empty<MemberRow>());
        public Task UpdateMemberRoleAsync(Guid organizationId, Guid userId, int role, CancellationToken ct = default) => Task.CompletedTask;
        public Task RemoveMemberAsync(Guid organizationId, Guid userId, CancellationToken ct = default) => Task.CompletedTask;
        public Task<int> CountByRoleAsync(Guid organizationId, int role, CancellationToken ct = default) => Task.FromResult(0);
    }

    private sealed class FakeRefreshTokens : IRefreshTokenRepository
    {
        public Task AddAsync(RefreshToken token, CancellationToken ct = default) => Task.CompletedTask;
        public Task<RefreshToken?> GetByHashAsync(string tokenHash, CancellationToken ct = default) => Task.FromResult<RefreshToken?>(null);
        public Task RevokeAsync(Guid id, Guid? replacedBy, CancellationToken ct = default) => Task.CompletedTask;
        public Task RevokeAllForUserAsync(Guid userId, CancellationToken ct = default) => Task.CompletedTask;
    }

    private sealed class FakeExternalLogins : IExternalLoginRepository
    {
        public Task<ExternalLogin?> GetAsync(AuthProvider provider, string providerKey, CancellationToken ct = default) => Task.FromResult<ExternalLogin?>(null);
        public Task AddAsync(ExternalLogin login, CancellationToken ct = default) => Task.CompletedTask;
    }

    private sealed class FakeJwt : IJwtTokenService
    {
        public AccessToken CreateAccessToken(User user, Guid organizationId, IEnumerable<string> roles) => new("jwt", Now.AddMinutes(15));
    }

    private sealed class FakeEmail : IEmailSender
    {
        public bool Fail;
        public readonly List<EmailMessage> Sent = new();
        public Task<EmailSendResult> SendAsync(EmailMessage message, CancellationToken ct = default)
        {
            Sent.Add(message);
            return Task.FromResult(Fail ? new EmailSendResult(false, null, "provider down") : new EmailSendResult(true, "msg-1", null));
        }
    }

    private sealed class FakeCurrentUser : ICurrentUser
    {
        public FakeCurrentUser(Guid userId) => UserId = userId;
        public Guid UserId { get; }
        public Guid OrganizationId => Guid.NewGuid();
        public string? Email => null;
        public bool IsAuthenticated => true;
        public bool HasOrganization => true;
        public IReadOnlyCollection<string> Roles => Array.Empty<string>();
    }

    private sealed class ListLogger : ILogger<AuthService>
    {
        private readonly object _gate = new();
        public readonly List<string> Messages = new();
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => true;
        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            lock (_gate) Messages.Add(formatter(state, exception));
        }
    }
}

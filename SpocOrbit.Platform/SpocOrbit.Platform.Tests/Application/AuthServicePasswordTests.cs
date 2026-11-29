using FluentAssertions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using SpocOrbit.Platform.Application.Configuration;
using SpocOrbit.Platform.Application.Models.Auth;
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

/// <summary>UTH-001: forgot / validate / reset / change password in AuthService. In-memory fakes with the real token generator and
/// PBKDF2 hasher; no DB or mail provider. The transactional single-use guard itself lives in SQL (PasswordResetTokenRepository).</summary>
public sealed class AuthServicePasswordTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 21, 10, 0, 0, TimeSpan.Zero);
    private const string OldPassword = "OldPassword123!";
    private const string NewPassword = "NewPassword123!";

    private readonly Pbkdf2PasswordHasher _hasher = new();
    private readonly TokenGenerator _tokens = new();
    private readonly FakeUsers _users = new();
    private readonly FakeRefreshTokens _refresh = new();
    private readonly FakeResetTokens _resets;
    private readonly FakeEmail _email = new();
    private readonly ListLogger _logger = new();
    private readonly FixedClock _clock = new();
    private readonly User _user;

    public AuthServicePasswordTests()
    {
        _resets = new FakeResetTokens(_users, _refresh);
        _user = new User { Email = "rajpal@example.com", NormalizedEmail = "RAJPAL@EXAMPLE.COM", DisplayName = "Rajpal", Status = UserStatus.Active, PasswordHash = _hasher.Hash(OldPassword) };
        _users.Add(_user);
    }

    private AuthService Service() =>
        new(_users, null!, _refresh, _resets, null!, _hasher, null!, _tokens, _clock,
            Options.Create(new AuthServiceOptions { FrontendUrl = "https://app.example.com/", PasswordResetMinutes = 30, PasswordResetCooldownSeconds = 60 }),
            _email, new EmailOptions { SupportEmail = "help@example.com" }, _logger, null!);

    private string RawTokenFromEmail() =>
        Uri.UnescapeDataString(_email.Sent.Last().TextBody.Split("token=")[1].Split('\n')[0].Trim());

    // ---------------- forgot password ----------------

    [Fact]
    public async Task ForgotPassword_RegisteredEmail_StoresOnlyTheHash_AndSendsBrandedLinkWith30MinuteExpiry()
    {
        await Service().ForgotPasswordAsync("  Rajpal@Example.com ");

        var mail = _email.Sent.Should().ContainSingle().Subject;
        var token = _resets.Tokens.Should().ContainSingle().Subject;
        var raw = RawTokenFromEmail();

        mail.ToEmail.Should().Be(_user.Email);
        mail.HtmlBody.Should().Contain("https://app.example.com/reset-password?token=").And.Contain("30 minutes").And.Contain("Hi Rajpal")
            .And.Contain("Connect Marketing. Accelerate Growth.").And.Contain("help@example.com");
        token.TokenHash.Should().Be(_tokens.Hash(raw)).And.NotBe(raw);
        mail.HtmlBody.Should().NotContain(token.TokenHash);
        token.ExpiresAt.Should().Be(Now.AddMinutes(30));
    }

    [Fact]
    public async Task ForgotPassword_UnknownEmail_CompletesSilently_WithoutTokenOrEmail()
    {
        await Service().Invoking(s => s.ForgotPasswordAsync("nobody@example.com")).Should().NotThrowAsync();

        _resets.Tokens.Should().BeEmpty();
        _email.Sent.Should().BeEmpty();
    }

    [Fact]
    public async Task ForgotPassword_PendingVerificationAccount_IsEligible_AndStaysUnverified()
    {
        _user.Status = UserStatus.PendingVerification; // AUTH-002 decision

        await Service().ForgotPasswordAsync(_user.Email);

        _email.Sent.Should().ContainSingle();
        _user.Status.Should().Be(UserStatus.PendingVerification);
    }

    [Fact]
    public async Task ForgotPassword_NewRequestAfterCooldown_InvalidatesThePreviousToken()
    {
        await Service().ForgotPasswordAsync(_user.Email);
        var first = RawTokenFromEmail();
        _clock.Advance(TimeSpan.FromMinutes(2));

        await Service().ForgotPasswordAsync(_user.Email);

        _resets.Tokens.Should().HaveCount(2);
        var ex = await Service().Invoking(s => s.ValidateResetTokenAsync(first)).Should().ThrowAsync<ValidationException>();
        ex.Which.Errors["code"].Should().Equal(PasswordErrorCodes.ResetTokenUsed);
        (await Service().ValidateResetTokenAsync(RawTokenFromEmail())).Status.Should().Be(ResetTokenStatus.Valid);
    }

    [Fact]
    public async Task ForgotPassword_EmailDeliveryFails_DoesNotThrow_AndLogsNoAddressOrToken()
    {
        _email.Fail = true;

        await Service().Invoking(s => s.ForgotPasswordAsync(_user.Email)).Should().NotThrowAsync();

        _logger.Messages.Should().ContainSingle();
        _logger.Messages.Should().NotContain(m => m.Contains(_user.Email, StringComparison.OrdinalIgnoreCase) || m.Contains("token="));
    }

    // ---------------- validate / reset ----------------

    [Fact]
    public async Task ValidateResetToken_UsableToken_ReturnsValid_WithoutConsumingIt()
    {
        await Service().ForgotPasswordAsync(_user.Email);
        var raw = RawTokenFromEmail();

        (await Service().ValidateResetTokenAsync(raw)).Status.Should().Be(ResetTokenStatus.Valid);

        _resets.Tokens.Single().UsedAt.Should().BeNull();
    }

    [Fact]
    public async Task ValidateResetToken_UsableToken_ReturnsMaskedEmail_NeverTheFullAddress()
    {
        await Service().ForgotPasswordAsync(_user.Email);

        var result = await Service().ValidateResetTokenAsync(RawTokenFromEmail());

        result.MaskedEmail.Should().Be("ra****@example.com");
        result.MaskedEmail.Should().NotContain("rajpal");
    }

    [Theory]
    [InlineData("invalid", PasswordErrorCodes.ResetTokenInvalid)]
    [InlineData("expired", PasswordErrorCodes.ResetTokenExpired)]
    [InlineData("used", PasswordErrorCodes.ResetTokenUsed)]
    public async Task ValidateAndReset_UnusableToken_ReturnSafeCode_AndLeavePasswordUnchanged(string state, string expectedCode)
    {
        await Service().ForgotPasswordAsync(_user.Email);
        var raw = state == "invalid" ? "not-a-real-token" : RawTokenFromEmail();
        if (state == "expired") _clock.Advance(TimeSpan.FromMinutes(31));
        if (state == "used") await Service().ResetPasswordAsync(raw, "FirstReset123!");
        var hashBefore = _user.PasswordHash;

        var validate = await Service().Invoking(s => s.ValidateResetTokenAsync(raw)).Should().ThrowAsync<ValidationException>();
        var reset = await Service().Invoking(s => s.ResetPasswordAsync(raw, NewPassword)).Should().ThrowAsync<ValidationException>();

        validate.Which.Errors["code"].Should().Equal(expectedCode);
        reset.Which.Errors["code"].Should().Equal(expectedCode);
        _user.PasswordHash.Should().Be(hashBefore);
    }

    [Fact]
    public async Task ResetPassword_ValidToken_SetsNewPassword_ConsumesToken_AndRevokesSessions()
    {
        await Service().ForgotPasswordAsync(_user.Email);

        await Service().ResetPasswordAsync(RawTokenFromEmail(), NewPassword);

        _hasher.Verify(NewPassword, _user.PasswordHash).Should().BeTrue();
        _hasher.Verify(OldPassword, _user.PasswordHash).Should().BeFalse();
        _resets.Tokens.Single().UsedAt.Should().Be(Now);
        _refresh.RevokedFor.Should().Equal(_user.Id);
    }

    [Fact]
    public async Task ResetPassword_ConcurrentRequestsWithOneToken_ExactlyOneSucceeds()
    {
        await Service().ForgotPasswordAsync(_user.Email);
        var raw = RawTokenFromEmail();

        var attempts = await Task.WhenAll(Enumerable.Range(0, 2).Select(i => Task.Run(async () =>
        {
            try { await Service().ResetPasswordAsync(raw, $"Concurrent{i}23!"); return (string?)null; }
            catch (ValidationException ex) { return ex.Errors["code"].Single(); }
        })));

        attempts.Count(a => a is null).Should().Be(1);
        attempts.Where(a => a is not null).Should().Equal(PasswordErrorCodes.ResetTokenUsed);
    }

    // ---------------- change password ----------------

    [Fact]
    public async Task ChangePassword_CorrectCurrentPassword_UpdatesOnlyThatUser_AndKeepsSessions()
    {
        var other = new User { Email = "other@example.com", NormalizedEmail = "OTHER@EXAMPLE.COM", Status = UserStatus.Active, PasswordHash = _hasher.Hash(OldPassword) };
        _users.Add(other);
        var otherHash = other.PasswordHash;

        await Service().ChangePasswordAsync(_user.Id, OldPassword, NewPassword);

        _hasher.Verify(NewPassword, _user.PasswordHash).Should().BeTrue();
        other.PasswordHash.Should().Be(otherHash);
        _refresh.RevokedFor.Should().BeEmpty();
    }

    [Fact]
    public async Task ChangePassword_WrongCurrentPassword_IsRejected_AndPasswordUnchanged()
    {
        var hashBefore = _user.PasswordHash;

        var ex = await Service().Invoking(s => s.ChangePasswordAsync(_user.Id, "WrongPassword1!", NewPassword)).Should().ThrowAsync<ValidationException>();

        ex.Which.Errors["code"].Should().Equal(PasswordErrorCodes.CurrentPasswordIncorrect);
        _user.PasswordHash.Should().Be(hashBefore);
    }

    [Fact]
    public async Task ChangePassword_AccountWithoutPassword_ReturnsPasswordNotSet()
    {
        _user.PasswordHash = null!; // OAuth-only account, as Dapper materialises a NULL column

        var ex = await Service().Invoking(s => s.ChangePasswordAsync(_user.Id, OldPassword, NewPassword)).Should().ThrowAsync<ValidationException>();

        ex.Which.Errors["code"].Should().Equal(PasswordErrorCodes.PasswordNotSet);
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
        private readonly List<User> _rows = new();
        public void Add(User u) => _rows.Add(u);
        public Task<User?> GetByIdAsync(Guid id, CancellationToken ct = default) => Task.FromResult(_rows.FirstOrDefault(u => u.Id == id));
        public Task<User?> GetByEmailAsync(string normalizedEmail, CancellationToken ct = default) => Task.FromResult(_rows.FirstOrDefault(u => u.NormalizedEmail == normalizedEmail));
        public Task AddAsync(User user, CancellationToken ct = default) { _rows.Add(user); return Task.CompletedTask; }
        public Task UpdatePasswordAsync(Guid userId, string passwordHash, CancellationToken ct = default)
        {
            _rows.Single(u => u.Id == userId).PasswordHash = passwordHash;
            return Task.CompletedTask;
        }
        public Task<IReadOnlyList<string>> GetRolesAsync(Guid userId, Guid organizationId, CancellationToken ct = default) => Task.FromResult<IReadOnlyList<string>>(Array.Empty<string>());
        public Task<Guid> GetPrimaryOrganizationIdAsync(Guid userId, CancellationToken ct = default) => Task.FromResult(Guid.Empty);
        public Task<bool> MarkEmailVerifiedAsync(Guid userId, DateTimeOffset now, CancellationToken ct = default) => Task.FromResult(false);
    }

    private sealed class FakeRefreshTokens : IRefreshTokenRepository
    {
        public readonly List<Guid> RevokedFor = new();
        public Task AddAsync(RefreshToken token, CancellationToken ct = default) => Task.CompletedTask;
        public Task<RefreshToken?> GetByHashAsync(string tokenHash, CancellationToken ct = default) => Task.FromResult<RefreshToken?>(null);
        public Task RevokeAsync(Guid id, Guid? replacedBy, CancellationToken ct = default) => Task.CompletedTask;
        public Task RevokeAllForUserAsync(Guid userId, CancellationToken ct = default) { RevokedFor.Add(userId); return Task.CompletedTask; }
    }

    /// <summary>Mirrors the SQL contract: the conditional "unused and unexpired" update is atomic, and the follow-up writes happen only for the winner.</summary>
    private sealed class FakeResetTokens : IPasswordResetTokenRepository
    {
        private readonly object _gate = new();
        private readonly FakeUsers _users;
        private readonly FakeRefreshTokens _refresh;
        public readonly List<PasswordResetToken> Tokens = new();

        public FakeResetTokens(FakeUsers users, FakeRefreshTokens refresh) { _users = users; _refresh = refresh; }

        public Task AddAsync(PasswordResetToken token, CancellationToken ct = default) { lock (_gate) Tokens.Add(token); return Task.CompletedTask; }

        public Task<PasswordResetToken?> GetByHashAsync(string tokenHash, CancellationToken ct = default)
        {
            lock (_gate) return Task.FromResult(Tokens.FirstOrDefault(x => x.TokenHash == tokenHash));
        }

        public Task InvalidateActiveForUserAsync(Guid userId, DateTimeOffset now, CancellationToken ct = default)
        {
            lock (_gate) foreach (var t in Tokens.Where(x => x.UserId == userId && x.UsedAt is null)) t.UsedAt = now;
            return Task.CompletedTask;
        }

        public Task<int> CountCreatedSinceAsync(Guid userId, DateTimeOffset since, CancellationToken ct = default)
        {
            lock (_gate) return Task.FromResult(Tokens.Count(x => x.UserId == userId && x.CreatedAt >= since));
        }

        public async Task<bool> ConsumeAndSetPasswordAsync(Guid tokenId, Guid userId, string passwordHash, DateTimeOffset now, CancellationToken ct = default)
        {
            lock (_gate)
            {
                var t = Tokens.Single(x => x.Id == tokenId);
                if (t.UserId != userId || t.UsedAt is not null || t.ExpiresAt <= now) return false;
                foreach (var x in Tokens.Where(x => x.UserId == userId && x.UsedAt is null)) x.UsedAt = now;
            }
            await _users.UpdatePasswordAsync(userId, passwordHash, ct);
            await _refresh.RevokeAllForUserAsync(userId, ct);
            return true;
        }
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

    private sealed class ListLogger : ILogger<AuthService>
    {
        public readonly List<string> Messages = new();
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => true;
        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
            Messages.Add(formatter(state, exception));
    }
}

using SpocOrbit.Platform.Application.Configuration;
using SpocOrbit.Platform.Application.Models.Auth;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Application.Ports.Out;
using SpocOrbit.Platform.Domain.Abstractions;
using SpocOrbit.Platform.Domain.Constants;
using SpocOrbit.Platform.Domain.Entities.Identity;
using SpocOrbit.Platform.Domain.Enum;
using SpocOrbit.Platform.Domain.Exceptions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace SpocOrbit.Platform.Application.Services;

public sealed class AuthService : IAuthService
{
    private readonly IUserRepository _users;
    private readonly IOrganizationRepository _orgs;
    private readonly IRefreshTokenRepository _refreshTokens;
    private readonly IPasswordResetTokenRepository _resetTokens;
    private readonly IExternalLoginRepository _externalLogins;
    private readonly IPasswordHasher _passwordHasher;
    private readonly IJwtTokenService _jwt;
    private readonly ITokenGenerator _tokens;
    private readonly IClock _clock;
    private readonly AuthServiceOptions _options;
    private readonly IEmailSender _emailSender;
    private readonly EmailOptions _emailOptions;
    private readonly ILogger<AuthService> _logger;
    private readonly IEmailVerificationTokenRepository _verificationTokens;

    public AuthService(
        IUserRepository users,
        IOrganizationRepository orgs,
        IRefreshTokenRepository refreshTokens,
        IPasswordResetTokenRepository resetTokens,
        IExternalLoginRepository externalLogins,
        IPasswordHasher passwordHasher,
        IJwtTokenService jwt,
        ITokenGenerator tokens,
        IClock clock,
        IOptions<AuthServiceOptions> options,
        IEmailSender emailSender,
        EmailOptions emailOptions,
        ILogger<AuthService> logger,
        IEmailVerificationTokenRepository verificationTokens)
    {
        _users = users;
        _orgs = orgs;
        _refreshTokens = refreshTokens;
        _resetTokens = resetTokens;
        _externalLogins = externalLogins;
        _passwordHasher = passwordHasher;
        _jwt = jwt;
        _tokens = tokens;
        _clock = clock;
        _options = options.Value;
        _emailSender = emailSender;
        _emailOptions = emailOptions;
        _logger = logger;
        _verificationTokens = verificationTokens;
    }

    private static string Normalize(string email) => email.Trim().ToUpperInvariant();

    public async Task<AuthResult> RegisterAsync(RegisterRequest request, string? ip, CancellationToken ct = default)
    {
        var normalized = Normalize(request.Email);
        if (await _users.GetByEmailAsync(normalized, ct) is not null)
        {
            throw new ConflictException("An account with this email already exists.");
        }

        var org = new Organization { Name = request.OrganizationName.Trim(), Slug = Slugify(request.OrganizationName) };
        var user = new User
        {
            Email = request.Email.Trim(),
            NormalizedEmail = normalized,
            DisplayName = request.DisplayName.Trim(),
            PasswordHash = _passwordHasher.Hash(request.Password),
            Status = UserStatus.PendingVerification // AUTH-002: unverified until the emailed link is used
        };

        await _users.AddAsync(user, ct);
        await _orgs.AddAsync(org, ct);
        await _orgs.AddMemberAsync(new OrganizationUser { OrganizationId = org.Id, UserId = user.Id, Role = OrganizationRole.Owner }, ct);

        // AUTH-002: only after the account is persisted. A failure here must not fail registration (the account already exists and the
        // user can use Resend), so it is logged by user id and swallowed.
        try
        {
            await SendVerificationEmailAsync(user, ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogWarning(ex, "Verification email for new user {UserId} could not be issued", user.Id);
        }

        return await IssueAsync(user, org.Id, new[] { nameof(OrganizationRole.Owner) }, ip, ct);
    }

    public async Task<AuthResult> LoginAsync(LoginRequest request, string? ip, CancellationToken ct = default)
    {
        var user = await _users.GetByEmailAsync(Normalize(request.Email), ct);
        if (user is null || string.IsNullOrEmpty(user.PasswordHash) || !_passwordHasher.Verify(request.Password, user.PasswordHash))
        {
            throw new UnauthorizedException("Invalid email or password.");
        }

        var orgId = await _users.GetPrimaryOrganizationIdAsync(user.Id, ct);
        var roles = await _users.GetRolesAsync(user.Id, orgId, ct);
        return await IssueAsync(user, orgId, roles, ip, ct);
    }

    public async Task<AuthResult> RefreshAsync(string refreshToken, string? ip, CancellationToken ct = default)
    {
        var hash = _tokens.Hash(refreshToken);
        var stored = await _refreshTokens.GetByHashAsync(hash, ct)
                     ?? throw new UnauthorizedException("Invalid refresh token.");

        if (!stored.IsActive(_clock.UtcNow))
        {
            throw new UnauthorizedException("Refresh token expired or revoked.");
        }

        var user = await _users.GetByIdAsync(stored.UserId, ct) ?? throw new UnauthorizedException("User not found.");
        var orgId = await _users.GetPrimaryOrganizationIdAsync(user.Id, ct);
        var roles = await _users.GetRolesAsync(user.Id, orgId, ct);

        // Rotate: issue a new refresh token, then revoke the old one pointing to the new.
        var result = await IssueAsync(user, orgId, roles, ip, ct);
        var newHash = _tokens.Hash(result.Tokens.RefreshToken);
        var replacement = await _refreshTokens.GetByHashAsync(newHash, ct);
        await _refreshTokens.RevokeAsync(stored.Id, replacement?.Id, ct);
        return result;
    }

    public async Task LogoutAsync(string? refreshToken, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(refreshToken)) return;
        var stored = await _refreshTokens.GetByHashAsync(_tokens.Hash(refreshToken), ct);
        if (stored is not null)
        {
            await _refreshTokens.RevokeAsync(stored.Id, null, ct);
        }
    }

    /// <inheritdoc />
    public async Task ForgotPasswordAsync(string email, CancellationToken ct = default)
    {
        // UTH-001: every early return below is silent so the caller's response never reveals whether the account exists.
        var user = await _users.GetByEmailAsync(Normalize(email), ct);
        // AUTH-002 decision: pending (unverified) accounts may also reset their password; it does not mark the email verified.
        if (user is null || user.Status is not (UserStatus.Active or UserStatus.PendingVerification)) return;

        if (string.IsNullOrWhiteSpace(_options.FrontendUrl))
        {
            _logger.LogWarning("Password reset requested for user {UserId} but Auth:FrontendUrl is not configured; no link was sent", user.Id);
            return;
        }

        var now = _clock.UtcNow;
        if (_options.PasswordResetCooldownSeconds > 0 &&
            await _resetTokens.CountCreatedSinceAsync(user.Id, now.AddSeconds(-_options.PasswordResetCooldownSeconds), ct) > 0)
        {
            return; // a link was sent moments ago; don't flood the inbox
        }

        await _resetTokens.InvalidateActiveForUserAsync(user.Id, now, ct);

        var (raw, tokenHash) = _tokens.CreateToken();
        await _resetTokens.AddAsync(new PasswordResetToken
        {
            UserId = user.Id,
            TokenHash = tokenHash,
            CreatedAt = now,
            ExpiresAt = now.AddMinutes(_options.PasswordResetMinutes)
        }, ct);

        var frontend = _options.FrontendUrl.TrimEnd('/');
        var link = $"{frontend}/reset-password?token={Uri.EscapeDataString(raw)}";
        var (subject, html, text) = PasswordResetEmailTemplate.Build(user.DisplayName, link, _options.PasswordResetMinutes, frontend, _emailOptions.SupportEmail);

        var result = await _emailSender.SendAsync(new EmailMessage(user.Email, user.DisplayName, subject, html, text), ct);
        if (!result.Success)
        {
            // Never log the address, link or token; the user id is enough to investigate.
            _logger.LogWarning("Password reset email for user {UserId} was not delivered: {EmailError}", user.Id, result.Error);
        }
    }

    /// <inheritdoc />
    public async Task<ResetTokenStatus> ValidateResetTokenAsync(string token, CancellationToken ct = default)
    {
        var stored = await GetUsableResetTokenAsync(token, ct);
        // FE-AUTH-RP-001: the Set a New Password page shows which account is being reset, masked so a leaked link reveals little.
        var user = await _users.GetByIdAsync(stored.UserId, ct);
        return new ResetTokenStatus(ResetTokenStatus.Valid, stored.ExpiresAt, MaskEmail(user?.Email));
    }

    /// <summary>FE-AUTH-RP-001: keeps the first two characters of the local part (one if it is that short) and the domain.</summary>
    private static string? MaskEmail(string? email)
    {
        if (string.IsNullOrWhiteSpace(email)) return null;
        var at = email.IndexOf('@');
        if (at <= 0 || at == email.Length - 1) return null;
        var keep = at > 2 ? 2 : 1;
        return string.Concat(email.AsSpan(0, keep), "****", email.AsSpan(at));
    }

    /// <inheritdoc />
    public async Task ResetPasswordAsync(string token, string newPassword, CancellationToken ct = default)
    {
        var stored = await GetUsableResetTokenAsync(token, ct);

        // UTH-001: token consumption, password update, invalidation of other reset tokens and refresh-token revocation
        // commit together; a concurrent request that lost the race gets "already used".
        var consumed = await _resetTokens.ConsumeAndSetPasswordAsync(stored.Id, stored.UserId, _passwordHasher.Hash(newPassword), _clock.UtcNow, ct);
        if (!consumed)
        {
            throw TokenError(PasswordErrorCodes.ResetTokenUsed, "This reset link has already been used.");
        }
    }

    /// <inheritdoc />
    public async Task ChangePasswordAsync(Guid userId, string currentPassword, string newPassword, CancellationToken ct = default)
    {
        var user = await _users.GetByIdAsync(userId, ct) ?? throw new UnauthorizedException("User not found.");

        if (string.IsNullOrEmpty(user.PasswordHash))
        {
            throw PasswordError("currentPassword", PasswordErrorCodes.PasswordNotSet,
                "This account has no password yet. Use Forgot password to set one.");
        }

        // 422 rather than 401: a 401 would be treated by the web app as an expired session.
        if (!_passwordHasher.Verify(currentPassword, user.PasswordHash))
        {
            throw PasswordError("currentPassword", PasswordErrorCodes.CurrentPasswordIncorrect, "Current password is incorrect.");
        }

        // UTH-001 decision: existing sessions are kept after a change (documented in UTH-001-BE-NOTES.md).
        await _users.UpdatePasswordAsync(user.Id, _passwordHasher.Hash(newPassword), ct);
    }

    /// <inheritdoc />
    public async Task<EmailVerificationResult> VerifyEmailAsync(string token, CancellationToken ct = default)
    {
        var stored = await _verificationTokens.GetByHashAsync(_tokens.Hash(token), ct);
        if (stored is null) throw VerifyTokenError(EmailVerificationErrorCodes.TokenInvalid, "This verification link is invalid.");

        var user = await _users.GetByIdAsync(stored.UserId, ct);
        if (user is null) throw VerifyTokenError(EmailVerificationErrorCodes.TokenInvalid, "This verification link is invalid.");

        // AUTH-002 (AC7): a verified account gets a safe result and no token is touched, even for an old or used link.
        if (user.IsEmailVerified) return new EmailVerificationResult(EmailVerificationResult.AlreadyVerified);

        if (stored.UsedAt is not null) throw VerifyTokenError(EmailVerificationErrorCodes.TokenUsed, "This verification link has already been used.");
        var now = _clock.UtcNow;
        if (stored.ExpiresAt <= now) throw VerifyTokenError(EmailVerificationErrorCodes.TokenExpired, "This verification link has expired.");

        // AUTH-002 (AC4/AC6): token consumption and the status change commit together; a concurrent request that lost the race
        // sees the account already verified, otherwise the token is reported as used.
        if (!await _verificationTokens.ConsumeAndVerifyAsync(stored.Id, user.Id, now, ct))
        {
            var current = await _users.GetByIdAsync(user.Id, ct);
            if (current is not null && current.IsEmailVerified) return new EmailVerificationResult(EmailVerificationResult.AlreadyVerified);
            throw VerifyTokenError(EmailVerificationErrorCodes.TokenUsed, "This verification link has already been used.");
        }

        _logger.LogInformation("Email verified for user {UserId}", user.Id);
        return new EmailVerificationResult(EmailVerificationResult.Verified);
    }

    /// <inheritdoc />
    public async Task ResendVerificationAsync(string email, CancellationToken ct = default)
    {
        // AUTH-002: every early return below is silent so the caller's response never reveals whether the account exists or is verified.
        var user = await _users.GetByEmailAsync(Normalize(email), ct);
        if (user is null || user.IsEmailVerified) return;

        var now = _clock.UtcNow;
        if (_options.EmailVerificationCooldownSeconds > 0 &&
            await _verificationTokens.CountCreatedSinceAsync(user.Id, now.AddSeconds(-_options.EmailVerificationCooldownSeconds), ct) > 0)
        {
            _logger.LogInformation("Verification resend for user {UserId} suppressed: {Reason}", user.Id, "cooldown");
            return;
        }

        if (_options.EmailVerificationMaxPerWindow > 0 &&
            await _verificationTokens.CountCreatedSinceAsync(user.Id, now.AddMinutes(-_options.EmailVerificationWindowMinutes), ct) >= _options.EmailVerificationMaxPerWindow)
        {
            _logger.LogWarning("Verification resend for user {UserId} suppressed: {Reason}", user.Id, "window");
            return;
        }

        await SendVerificationEmailAsync(user, ct);
    }

    /// <inheritdoc />
    public async Task<bool> IsEmailVerifiedAsync(Guid userId, CancellationToken ct = default)
    {
        var user = await _users.GetByIdAsync(userId, ct);
        return user is not null && user.IsEmailVerified;
    }

    /// <summary>AUTH-002: replaces any active verification link with a new one and emails it. Logs only the user id (never the address, link or token);
    /// delivery failures are logged, not thrown.</summary>
    private async Task SendVerificationEmailAsync(User user, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(_options.FrontendUrl))
        {
            _logger.LogWarning("Verification email for user {UserId} not sent: Auth:FrontendUrl is not configured", user.Id);
            return;
        }

        var now = _clock.UtcNow;
        await _verificationTokens.InvalidateActiveForUserAsync(user.Id, now, ct);

        var (raw, tokenHash) = _tokens.CreateToken();
        await _verificationTokens.AddAsync(new EmailVerificationToken
        {
            UserId = user.Id,
            TokenHash = tokenHash,
            CreatedAt = now,
            ExpiresAt = now.AddHours(_options.EmailVerificationHours)
        }, ct);

        var frontend = _options.FrontendUrl.TrimEnd('/');
        var link = $"{frontend}/verify-email?token={Uri.EscapeDataString(raw)}";
        var (subject, html, text) = EmailVerificationEmailTemplate.Build(user.DisplayName, link, _options.EmailVerificationHours, frontend, _emailOptions.SupportEmail);

        var result = await _emailSender.SendAsync(new EmailMessage(user.Email, user.DisplayName, subject, html, text), ct);
        if (result.Success)
        {
            _logger.LogInformation("Verification email sent to user {UserId}", user.Id);
        }
        else
        {
            _logger.LogWarning("Verification email for user {UserId} was not delivered: {EmailError}", user.Id, result.Error);
        }
    }

    private static ValidationException VerifyTokenError(string code, string message) => PasswordError("token", code, message);

    /// <summary>Looks up a reset token by the hash of the raw value and classifies it: invalid, already used, expired, or usable.</summary>
    private async Task<PasswordResetToken> GetUsableResetTokenAsync(string token, CancellationToken ct)
    {
        var stored = await _resetTokens.GetByHashAsync(_tokens.Hash(token), ct);
        if (stored is null) throw TokenError(PasswordErrorCodes.ResetTokenInvalid, "This reset link is invalid.");
        if (stored.UsedAt is not null) throw TokenError(PasswordErrorCodes.ResetTokenUsed, "This reset link has already been used.");
        if (stored.ExpiresAt <= _clock.UtcNow) throw TokenError(PasswordErrorCodes.ResetTokenExpired, "This reset link has expired.");
        return stored;
    }

    private static ValidationException TokenError(string code, string message) => PasswordError("token", code, message);

    private static ValidationException PasswordError(string field, string code, string message) =>
        new(new Dictionary<string, string[]>
        {
            [field] = new[] { message },
            ["code"] = new[] { code }
        });

    public async Task<AuthResult> ExternalLoginAsync(ExternalUserInfo info, string? ip, CancellationToken ct = default)
    {
        var link = await _externalLogins.GetAsync(info.Provider, info.ProviderKey, ct);
        User user;
        Guid orgId;

        if (link is not null)
        {
            user = await _users.GetByIdAsync(link.UserId, ct) ?? throw new UnauthorizedException("User not found.");
            orgId = await _users.GetPrimaryOrganizationIdAsync(user.Id, ct);
        }
        else
        {
            var existing = await _users.GetByEmailAsync(Normalize(info.Email), ct);
            if (existing is not null)
            {
                user = existing;
                orgId = await _users.GetPrimaryOrganizationIdAsync(user.Id, ct);

                // AUTH-002 decision: the provider has verified this address, so a pending password account with the same email becomes verified.
                if (!user.IsEmailVerified)
                {
                    var now = _clock.UtcNow;
                    if (await _users.MarkEmailVerifiedAsync(user.Id, now, ct))
                    {
                        await _verificationTokens.InvalidateActiveForUserAsync(user.Id, now, ct);
                        user.Status = UserStatus.Active;
                        user.EmailVerifiedAt = now;
                        _logger.LogInformation("Email verified for user {UserId} via external sign-in", user.Id);
                    }
                }
            }
            else
            {
                // First time we've seen this person: create an org + user.
                var org = new Organization { Name = info.DisplayName ?? info.Email, Slug = Slugify(info.DisplayName ?? info.Email) };
                user = new User
                {
                    Email = info.Email.Trim(),
                    NormalizedEmail = Normalize(info.Email),
                    DisplayName = info.DisplayName,
                    Status = UserStatus.Active
                };
                await _users.AddAsync(user, ct);
                await _orgs.AddAsync(org, ct);
                await _orgs.AddMemberAsync(new OrganizationUser { OrganizationId = org.Id, UserId = user.Id, Role = OrganizationRole.Owner }, ct);
                orgId = org.Id;
            }

            await _externalLogins.AddAsync(new ExternalLogin
            {
                UserId = user.Id,
                Provider = info.Provider,
                ProviderKey = info.ProviderKey
            }, ct);
        }

        var roles = await _users.GetRolesAsync(user.Id, orgId, ct);
        return await IssueAsync(user, orgId, roles, ip, ct);
    }

    public async Task<UserProfile> GetProfileAsync(Guid userId, Guid organizationId, CancellationToken ct = default)
    {
        var user = await _users.GetByIdAsync(userId, ct) ?? throw new NotFoundException("User", userId);
        var roles = await _users.GetRolesAsync(userId, organizationId, ct);
        return ToProfile(user, organizationId, roles);
    }

    public async Task<AuthResult> IssueSessionAsync(Guid userId, Guid organizationId, string? ip, CancellationToken ct = default)
    {
        var user = await _users.GetByIdAsync(userId, ct) ?? throw new UnauthorizedException("User not found.");
        var roles = await _users.GetRolesAsync(userId, organizationId, ct);
        if (roles.Count == 0)
        {
            throw new ForbiddenException("You are not a member of this organization.");
        }
        return await IssueAsync(user, organizationId, roles, ip, ct);
    }

    private async Task<AuthResult> IssueAsync(User user, Guid orgId, IReadOnlyList<string> roles, string? ip, CancellationToken ct)
    {
        var access = _jwt.CreateAccessToken(user, orgId, roles);
        var (rawRefresh, refreshHash) = _tokens.CreateToken();
        var refreshExpires = _clock.UtcNow.AddDays(_options.RefreshTokenDays);

        await _refreshTokens.AddAsync(new RefreshToken
        {
            UserId = user.Id,
            TokenHash = refreshHash,
            ExpiresAt = refreshExpires,
            CreatedIp = ip
        }, ct);

        var profile = ToProfile(user, orgId, roles);
        return new AuthResult(profile, new TokenPair(access.Token, access.ExpiresAtUtc, rawRefresh, refreshExpires));
    }

    /// <summary>AUTH-002: one mapping for every profile response (login, register, refresh, OAuth, /me), incl. verification time and account status.</summary>
    private static UserProfile ToProfile(User user, Guid orgId, IReadOnlyList<string> roles) =>
        new(user.Id, user.Email, user.DisplayName, orgId, roles, user.IsEmailVerified, user.EmailVerifiedAt, AccountStatuses.From(user.Status));

    private static string Slugify(string value)
    {
        var slug = new string(value.Trim().ToLowerInvariant()
            .Select(c => char.IsLetterOrDigit(c) ? c : '-').ToArray());
        while (slug.Contains("--")) slug = slug.Replace("--", "-");
        return slug.Trim('-') + "-" + Guid.NewGuid().ToString("N")[..6];
    }
}

/// <summary>Application-level auth timings (bound from configuration by the host).</summary>
public sealed class AuthServiceOptions
{
    public const string SectionName = "Auth";
    public int RefreshTokenDays { get; set; } = 14;

    /// <summary>UTH-001: lifetime of a password reset link (the approved design communicates 30 minutes).</summary>
    public int PasswordResetMinutes { get; set; } = 30;

    /// <summary>UTH-001: minimum gap between two reset emails for the same account; 0 disables the cooldown.</summary>
    public int PasswordResetCooldownSeconds { get; set; } = 60;

    /// <summary>UTH-001: trusted web app base URL used to build reset links (bound from Auth:FrontendUrl, never from the request).</summary>
    public string FrontendUrl { get; set; } = string.Empty;

    /// <summary>AUTH-002: lifetime of an email verification link (the approved design communicates 24 hours).</summary>
    public int EmailVerificationHours { get; set; } = 24;

    /// <summary>AUTH-002: minimum gap between two verification emails for the same account (matches the 60-second UI cooldown); 0 disables it.</summary>
    public int EmailVerificationCooldownSeconds { get; set; } = 60;

    /// <summary>AUTH-002: maximum verification emails per account within <see cref="EmailVerificationWindowMinutes"/>; 0 disables the window.</summary>
    public int EmailVerificationMaxPerWindow { get; set; } = 5;

    /// <summary>AUTH-002: length of the rolling resend window, in minutes.</summary>
    public int EmailVerificationWindowMinutes { get; set; } = 60;
}

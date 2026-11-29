using SpocOrbit.Platform.Application.Models.Websites;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Application.Ports.Out;
using SpocOrbit.Platform.Domain.Abstractions;
using SpocOrbit.Platform.Domain.Enum;
using SpocOrbit.Platform.Domain.Exceptions;

namespace SpocOrbit.Platform.Application.Services;

public sealed class WebsiteVerificationService : IWebsiteVerificationService
{
    public const string MetaName = "spocorbit-site-verification";
    private static readonly TimeSpan TokenLifetime = TimeSpan.FromDays(7);

    private readonly IWebsiteRepository _websites;
    private readonly IWebsiteVerificationRepository _verifications;
    private readonly IWebsiteVerifier _verifier;
    private readonly ITokenGenerator _tokens;
    private readonly IClock _clock;

    public WebsiteVerificationService(
        IWebsiteRepository websites,
        IWebsiteVerificationRepository verifications,
        IWebsiteVerifier verifier,
        ITokenGenerator tokens,
        IClock clock)
    {
        _websites = websites;
        _verifications = verifications;
        _verifier = verifier;
        _tokens = tokens;
        _clock = clock;
    }

    public async Task<VerificationChallenge> IssueTokenAsync(Guid organizationId, Guid websiteId, CancellationToken ct = default)
    {
        await EnsureWebsiteAsync(organizationId, websiteId, ct);

        // Raw token is returned to the owner; only its hash is persisted.
        var (raw, hash) = _tokens.CreateToken();
        var expiresAt = _clock.UtcNow.Add(TokenLifetime);

        await _verifications.UpsertAsync(websiteId, organizationId, (int)WebsiteVerificationMethod.MetaTag, hash,
            (int)VerificationChallengeStatus.Pending, expiresAt, ct);

        return new VerificationChallenge(
            WebsiteVerificationMethod.MetaTag.ToString(),
            MetaName,
            raw,
            $"<meta name=\"{MetaName}\" content=\"{raw}\" />",
            expiresAt);
    }

    public async Task<VerificationStatusDto> GetStatusAsync(Guid organizationId, Guid websiteId, CancellationToken ct = default)
    {
        var website = await EnsureWebsiteAsync(organizationId, websiteId, ct);
        var challenge = await _verifications.GetAsync(websiteId, ct);
        return ToStatus(website, challenge);
    }

    public async Task<VerificationStatusDto> VerifyAsync(Guid organizationId, Guid websiteId, Guid? actorUserId, CancellationToken ct = default)
    {
        var website = await EnsureWebsiteAsync(organizationId, websiteId, ct);

        var challenge = await _verifications.GetAsync(websiteId, ct)
                        ?? throw ValidationExceptionFor("verification", "Request a verification token first.");

        var now = _clock.UtcNow;
        await _verifications.IncrementAttemptAsync(websiteId, now, ct);

        // Expired?
        if (now > challenge.ExpiresAt || (VerificationChallengeStatus)challenge.Status == VerificationChallengeStatus.Expired)
        {
            await _verifications.SetStatusAsync(websiteId, (int)VerificationChallengeStatus.Expired, null, ct);
            await AuditAndFail(organizationId, websiteId, actorUserId, VerificationOutcome.Expired, "Verification token expired.", ct);
            throw ValidationExceptionFor("verification", "Your verification token has expired. Request a new one.");
        }

        if ((VerificationChallengeStatus)challenge.Status == VerificationChallengeStatus.Revoked)
        {
            throw ValidationExceptionFor("verification", "This verification token was revoked. Request a new one.");
        }

        // Fetch the site and look for a meta token whose hash matches the stored hash.
        IReadOnlyList<string> found;
        try
        {
            found = await _verifier.FindTokensAsync(website.Url, MetaName, ct);
        }
        catch (Exception ex)
        {
            await _websites.UpdateVerificationStatusAsync(organizationId, websiteId, (int)WebsiteVerificationStatus.Failed, ct);
            await _verifications.SetStatusAsync(websiteId, (int)VerificationChallengeStatus.Failed, null, ct);
            await AuditAndFail(organizationId, websiteId, actorUserId, VerificationOutcome.FetchError, Truncate(ex.Message), ct);
            throw ValidationExceptionFor("verification",
                "We couldn't reach your site to verify it. Check the URL is reachable over HTTPS and try again.");
        }

        var matched = found.Any(token => string.Equals(_tokens.Hash(token), challenge.TokenHash, StringComparison.Ordinal));

        if (!matched)
        {
            await _websites.UpdateVerificationStatusAsync(organizationId, websiteId, (int)WebsiteVerificationStatus.Failed, ct);
            await _verifications.SetStatusAsync(websiteId, (int)VerificationChallengeStatus.Failed, null, ct);
            await _verifications.AddAuditAsync(websiteId, organizationId, (int)VerificationOutcome.TokenNotFound,
                "Verification meta tag not found or did not match.", actorUserId, ct);
            throw ValidationExceptionFor("verification",
                "We couldn't find the verification tag on your site yet. Make sure it's published and try again.");
        }

        await _websites.UpdateVerificationStatusAsync(organizationId, websiteId, (int)WebsiteVerificationStatus.Verified, ct);
        await _verifications.SetStatusAsync(websiteId, (int)VerificationChallengeStatus.Verified, now, ct);
        await _verifications.AddAuditAsync(websiteId, organizationId, (int)VerificationOutcome.Success, null, actorUserId, ct);

        var updated = await _websites.GetAsync(organizationId, websiteId, ct)!;
        return ToStatus(updated!, await _verifications.GetAsync(websiteId, ct));
    }

    public async Task RevokeAsync(Guid organizationId, Guid websiteId, CancellationToken ct = default)
    {
        await EnsureWebsiteAsync(organizationId, websiteId, ct);
        await _verifications.SetStatusAsync(websiteId, (int)VerificationChallengeStatus.Revoked, null, ct);
        await _verifications.AddAuditAsync(websiteId, organizationId, (int)VerificationOutcome.TokenNotFound, "Token revoked by user.", null, ct);
    }

    public async Task EnsureVerifiedAsync(Guid organizationId, Guid websiteId, CancellationToken ct = default)
    {
        var website = await EnsureWebsiteAsync(organizationId, websiteId, ct);
        if ((WebsiteVerificationStatus)website.VerificationStatus != WebsiteVerificationStatus.Verified)
        {
            throw new ForbiddenException("Verify ownership of this website before monitoring it.");
        }
    }

    // ---- helpers ----

    private async Task<Models.Websites.WebsiteRow> EnsureWebsiteAsync(Guid organizationId, Guid websiteId, CancellationToken ct)
        => await _websites.GetAsync(organizationId, websiteId, ct) ?? throw new NotFoundException("Website", websiteId);

    private async Task AuditAndFail(Guid org, Guid websiteId, Guid? actor, VerificationOutcome outcome, string? detail, CancellationToken ct)
        => await _verifications.AddAuditAsync(websiteId, org, (int)outcome, detail, actor, ct);

    private static VerificationStatusDto ToStatus(Models.Websites.WebsiteRow website, WebsiteVerificationRow? c) => new(
        website.Id,
        ((WebsiteVerificationStatus)website.VerificationStatus).ToString(),
        c is null ? null : ((VerificationChallengeStatus)c.Status).ToString(),
        WebsiteVerificationMethod.MetaTag.ToString(),
        MetaName,
        c?.Attempts ?? 0,
        c?.ExpiresAt,
        c?.VerifiedAt);

    private static string Truncate(string s) => s.Length <= 300 ? s : s[..300];

    // Small helper to build the domain ValidationException with a single field error.
    private static ValidationException ValidationExceptionFor(string field, string message)
        => new(new Dictionary<string, string[]> { [field] = new[] { message } });
}

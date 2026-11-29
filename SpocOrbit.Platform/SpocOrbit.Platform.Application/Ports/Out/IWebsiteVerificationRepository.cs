using SpocOrbit.Platform.Application.Models.Websites;

namespace SpocOrbit.Platform.Application.Ports.Out;

/// <summary>Persistence for website ownership-verification challenges and their audit log.</summary>
public interface IWebsiteVerificationRepository
{
    Task<WebsiteVerificationRow?> GetAsync(Guid websiteId, CancellationToken ct = default);

    /// <summary>Creates or replaces the active challenge for a website.</summary>
    Task UpsertAsync(Guid websiteId, Guid organizationId, int method, string tokenHash, int status, DateTimeOffset expiresAt, CancellationToken ct = default);

    Task SetStatusAsync(Guid websiteId, int status, DateTimeOffset? verifiedAt, CancellationToken ct = default);

    Task IncrementAttemptAsync(Guid websiteId, DateTimeOffset attemptedAt, CancellationToken ct = default);

    /// <summary>Appends an immutable audit row for a verification attempt.</summary>
    Task AddAuditAsync(Guid websiteId, Guid organizationId, int outcome, string? detail, Guid? actorUserId, CancellationToken ct = default);
}

using SpocOrbit.Platform.Application.Models.Websites;

namespace SpocOrbit.Platform.Application.Ports.In;

/// <summary>Website ownership verification (DG-WEB-002). All operations are tenant-scoped.</summary>
public interface IWebsiteVerificationService
{
    Task<VerificationChallenge> IssueTokenAsync(Guid organizationId, Guid websiteId, CancellationToken ct = default);
    Task<VerificationStatusDto> GetStatusAsync(Guid organizationId, Guid websiteId, CancellationToken ct = default);
    Task<VerificationStatusDto> VerifyAsync(Guid organizationId, Guid websiteId, Guid? actorUserId, CancellationToken ct = default);
    Task RevokeAsync(Guid organizationId, Guid websiteId, CancellationToken ct = default);

    /// <summary>Throws <c>ForbiddenException</c> if the website is not verified (guards monitoring).</summary>
    Task EnsureVerifiedAsync(Guid organizationId, Guid websiteId, CancellationToken ct = default);
}

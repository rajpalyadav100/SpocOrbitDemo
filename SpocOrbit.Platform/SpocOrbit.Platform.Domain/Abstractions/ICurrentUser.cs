namespace SpocOrbit.Platform.Domain.Abstractions;

/// <summary>
/// Ambient information about the caller, resolved per request from the auth token.
/// Injected wherever tenant isolation or authorization decisions are needed.
/// </summary>
public interface ICurrentUser
{
    Guid UserId { get; }
    Guid OrganizationId { get; }
    string? Email { get; }
    bool IsAuthenticated { get; }
    bool HasOrganization { get; }
    IReadOnlyCollection<string> Roles { get; }
}

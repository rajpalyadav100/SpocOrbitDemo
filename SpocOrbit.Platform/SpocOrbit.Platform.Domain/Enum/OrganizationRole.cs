namespace SpocOrbit.Platform.Domain.Enum;

/// <summary>Role of a user within an organization (used by authorization policies).</summary>
public enum OrganizationRole
{
    Member = 0,
    Admin = 1,
    Owner = 2
}

namespace SpocOrbit.Platform.Domain.Enum;

/// <summary>How a user authenticates. Local = email + password; others are OAuth.</summary>
public enum AuthProvider
{
    Local = 0,
    Google = 1,
    GitHub = 2,
    Microsoft = 3
}

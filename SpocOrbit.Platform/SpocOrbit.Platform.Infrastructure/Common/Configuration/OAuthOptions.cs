namespace SpocOrbit.Platform.Infrastructure.Common.Configuration;

/// <summary>OAuth client settings per provider, bound from the "OAuth" configuration section.</summary>
public sealed class OAuthOptions
{
    public const string SectionName = "OAuth";
    public ProviderCredentials Google { get; set; } = new();
    public ProviderCredentials GitHub { get; set; } = new();
    public ProviderCredentials Microsoft { get; set; } = new();
}

public sealed class ProviderCredentials
{
    public string ClientId { get; set; } = string.Empty;
    public string ClientSecret { get; set; } = string.Empty;
}

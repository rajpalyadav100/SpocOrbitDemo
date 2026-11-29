namespace SpocOrbit.Platform.Infrastructure.Common.Configuration;

public sealed class JwtOptions
{
    public const string SectionName = "Jwt";
    public string Issuer { get; set; } = "spocorbit.spocdev";
    public string Audience { get; set; } = "spocorbit.clients";
    public string SigningKey { get; set; } = string.Empty;
    public int AccessTokenMinutes { get; set; } = 60;
}

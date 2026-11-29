namespace SpocOrbit.Platform.Infrastructure.Common.Configuration;

public sealed class DatabaseOptions
{
    public const string SectionName = "Database";
    public string ConnectionString { get; set; } = string.Empty;
    public bool RunMigrationsOnStartup { get; set; } = true;
}

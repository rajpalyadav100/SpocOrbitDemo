namespace SpocOrbit.Platform.Application.Ports.Out;

/// <summary>Applies pending SQL migration scripts at startup.</summary>
public interface IDatabaseMigrator
{
    Task MigrateAsync(CancellationToken cancellationToken = default);
}

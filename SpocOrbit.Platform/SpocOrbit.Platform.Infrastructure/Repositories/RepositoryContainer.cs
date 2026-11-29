using SpocOrbit.Platform.Application.Ports.Out;

namespace SpocOrbit.Platform.Infrastructure.Repositories;

/// <summary>
/// Concrete aggregation of repositories. Feature tickets add repository fields/properties
/// here and register the implementations in <see cref="DependencyInjection"/>.
/// </summary>
public sealed class RepositoryContainer : IRepositoryContainer
{
    public RepositoryContainer()
    {
        // Inject and expose feature repositories as they are implemented.
    }
}

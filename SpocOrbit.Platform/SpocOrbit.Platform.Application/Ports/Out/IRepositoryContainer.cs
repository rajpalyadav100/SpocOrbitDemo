namespace SpocOrbit.Platform.Application.Ports.Out;

/// <summary>
/// Aggregates repositories so services depend on one seam. Feature modules add
/// their repository properties here; implementations live in Infrastructure.
/// </summary>
public interface IRepositoryContainer
{
    // Populated per feature ticket, e.g.:
    // IWebsiteRepository WebsiteRepository { get; }
}

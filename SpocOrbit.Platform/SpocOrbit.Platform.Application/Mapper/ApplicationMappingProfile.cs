using AutoMapper;

namespace SpocOrbit.Platform.Application.Mapper;

/// <summary>
/// Root AutoMapper profile for the application layer. Feature modules add their own
/// <see cref="Profile"/> classes; all profiles in this assembly are auto-registered.
/// </summary>
public sealed class ApplicationMappingProfile : Profile
{
    public ApplicationMappingProfile()
    {
        // Feature maps are declared inside each feature folder.
    }
}

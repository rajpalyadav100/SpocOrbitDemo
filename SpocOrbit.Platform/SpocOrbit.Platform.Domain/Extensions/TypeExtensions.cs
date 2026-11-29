using System.Reflection;

namespace SpocOrbit.Platform.Domain.Extensions;

/// <summary>Reflection helpers shared by the DI/assembly-scanning registrations.</summary>
public static class TypeExtensions
{
    /// <summary>
    /// Returns every type that can be loaded from an assembly, tolerating partially
    /// loadable assemblies (used when scanning for validators, mappers and handlers).
    /// </summary>
    public static IEnumerable<Type> GetLoadableTypes(this Assembly assembly)
    {
        ArgumentNullException.ThrowIfNull(assembly);
        try
        {
            return assembly.GetTypes();
        }
        catch (ReflectionTypeLoadException ex)
        {
            return ex.Types.Where(t => t is not null)!;
        }
    }
}

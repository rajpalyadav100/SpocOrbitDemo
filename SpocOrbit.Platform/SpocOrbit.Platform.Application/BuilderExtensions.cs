using System.Reflection;
using SpocOrbit.Platform.Application.Behaviours;
using FluentValidation;
using MediatR;
using Microsoft.Extensions.DependencyInjection;

namespace SpocOrbit.Platform.Application;

/// <summary>
/// Registers everything the Application layer owns: MediatR handlers, pipeline behaviours,
/// AutoMapper profiles and FluentValidation validators found in this assembly.
/// </summary>
public static class BuilderExtensions
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        var assembly = Assembly.GetExecutingAssembly();

        services.AddMediatR(cfg => cfg.RegisterServicesFromAssembly(assembly));

        // Order matters: logging wraps validation wraps the handler.
        services.AddTransient(typeof(IPipelineBehavior<,>), typeof(LoggingBehaviour<,>));
        services.AddTransient(typeof(IPipelineBehavior<,>), typeof(ValidationBehaviour<,>));
        // AUTH-002: verified-email policy runs after shape validation, only for requests marked IRequiresVerifiedEmail.
        services.AddTransient(typeof(IPipelineBehavior<,>), typeof(VerifiedEmailBehaviour<,>));

        services.AddAutoMapper(cfg => { }, assembly);
        services.AddValidatorsFromAssembly(assembly, includeInternalTypes: true);

        // Aggregated service seam; feature services are exposed through this container.
        services.AddScoped<Ports.In.IServiceContainer, Containers.ServiceContainer>();

        return services;
    }
}

using SpocOrbit.Platform.WebApi.Constants;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.OpenApi.Models;

namespace SpocOrbit.Platform.WebApi.Extensions;

/// <summary>OpenAPI/Swagger side of the WebApi composition.</summary>
public static partial class BuilderExtensions
{
    public static IServiceCollection AddOpenApiDocumentation(this IServiceCollection services)
    {
        services.AddSwaggerGen(options =>
        {
            options.SwaggerDoc(SwaggerConstants.Version, new OpenApiInfo
            {
                Title = SwaggerConstants.Title,
                Version = SwaggerConstants.Version,
                Description = SwaggerConstants.Description
            });

            var scheme = new OpenApiSecurityScheme
            {
                Name = "Authorization",
                Type = SecuritySchemeType.Http,
                Scheme = "bearer",
                BearerFormat = "JWT",
                In = ParameterLocation.Header,
                Description = "Enter the JWT bearer token.",
                Reference = new OpenApiReference { Type = ReferenceType.SecurityScheme, Id = "Bearer" }
            };
            options.AddSecurityDefinition("Bearer", scheme);
            options.AddSecurityRequirement(new OpenApiSecurityRequirement { [scheme] = Array.Empty<string>() });
        });

        return services;
    }

    public static WebApplication UseSwaggerDocumentation(this WebApplication app)
    {
        app.UseSwagger();
        app.UseSwaggerUI(o =>
        {
            o.SwaggerEndpoint($"/swagger/{SwaggerConstants.Version}/swagger.json", SwaggerConstants.Title);
            o.DocumentTitle = SwaggerConstants.Title;
        });
        return app;
    }
}

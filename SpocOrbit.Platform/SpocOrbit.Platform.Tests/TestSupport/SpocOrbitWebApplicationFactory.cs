using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;

namespace SpocOrbit.Platform.Tests.TestSupport;

/// <summary>
/// Boots the real API in-memory for HTTP-level tests. Migrations are disabled so the
/// suite does not require a live SQL Server instance for anonymous-endpoint smoke tests.
/// </summary>
public sealed class SpocOrbitWebApplicationFactory : WebApplicationFactory<Program>
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.ConfigureAppConfiguration((_, config) =>
        {
            config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Database:RunMigrationsOnStartup"] = "false",
                ["Serilog:File:Enabled"] = "false",
                ["Jwt:SigningKey"] = "integration-test-signing-key-0123456789ABCDEF"
            });
        });
    }
}

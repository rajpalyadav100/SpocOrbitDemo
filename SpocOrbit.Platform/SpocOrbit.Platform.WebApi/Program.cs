using SpocOrbit.Platform.WebApi;
using Serilog;

// Bootstrap logger so failures during start-up are still captured. It also writes to the log file: under IIS in-process
// hosting console output is discarded, so a start-up crash would otherwise leave no trace on the server.
Log.Logger = new LoggerConfiguration()
    .WriteTo.Console()
    .WriteTo.File(LogFile.Resolve(AppContext.BaseDirectory, null), rollingInterval: RollingInterval.Day, shared: true,
        retainedFileCountLimit: LogFile.DefaultRetainedFiles)
    .CreateBootstrapLogger();

try
{
    Log.Information("SpocOrbit Platform API starting up");

    var builder = WebApplication.CreateBuilder(args);

    builder.Host.UseSerilog((context, services, config) =>
    {
        config.ReadFrom.Configuration(context.Configuration)
              .ReadFrom.Services(services)
              .Enrich.FromLogContext()
              .WriteTo.Console();

        // Rolling daily log files (default <app>/logs/spocorbit-YYYYMMDD.log). Settings: Serilog:File:Enabled, Path, RetainedFileCountLimit.
        var file = context.Configuration.GetSection("Serilog:File");
        if (file.GetValue("Enabled", true))
        {
            config.WriteTo.File(
                LogFile.Resolve(context.HostingEnvironment.ContentRootPath, file["Path"]),
                rollingInterval: RollingInterval.Day,
                retainedFileCountLimit: file.GetValue("RetainedFileCountLimit", LogFile.DefaultRetainedFiles),
                fileSizeLimitBytes: 50L * 1024 * 1024,
                rollOnFileSizeLimit: true,
                shared: true, // IIS overlapped recycle: the old and new worker process write the same file for a moment
                flushToDiskInterval: TimeSpan.FromSeconds(1),
                outputTemplate: "{Timestamp:yyyy-MM-dd HH:mm:ss.fff zzz} [{Level:u3}] {SourceContext} {Message:lj}{NewLine}{Exception}");
        }
    });

    var startup = new Startup(builder.Configuration);
    startup.ConfigureServices(builder.Services);

    var app = builder.Build();
    await startup.ConfigureAsync(app);

    app.Run();
}
catch (Exception ex)
{
    Log.Fatal(ex, "SpocOrbit Platform API failed to start");
    throw;
}
finally
{
    Log.CloseAndFlush();
}

// Exposed so the integration test host (WebApplicationFactory) can reference the entry point.
public partial class Program;

/// <summary>Where the server log files go. A relative path is resolved against the app folder, never the process working directory.</summary>
internal static class LogFile
{
    public const int DefaultRetainedFiles = 31;
    private const string DefaultPath = "logs/spocorbit-.log";

    public static string Resolve(string root, string? configured)
    {
        var path = string.IsNullOrWhiteSpace(configured) ? DefaultPath : configured;
        return Path.IsPathRooted(path) ? path : Path.Combine(root, path);
    }
}

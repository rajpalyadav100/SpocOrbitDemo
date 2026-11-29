using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Configuration;
using SpocOrbit.Platform.WebApi.Workers;
using Microsoft.Extensions.Hosting;
using SpocOrbit.Platform.Application;
using SpocOrbit.Platform.Application.Ports.Out;
using SpocOrbit.Platform.Infrastructure;
using SpocOrbit.Platform.Infrastructure.Common.Configuration;
using SpocOrbit.Platform.WebApi.Extensions;
using Microsoft.Extensions.Options;
using Serilog;

namespace SpocOrbit.Platform.WebApi;

/// <summary>
/// Composes services and the HTTP pipeline. Kept separate from <see cref="Program"/> so the
/// host bootstrap stays tiny and the composition is easy to read and test.
/// </summary>
public sealed class Startup
{
    public Startup(IConfiguration configuration) => Configuration = configuration;

    public IConfiguration Configuration { get; }

    public void ConfigureServices(IServiceCollection services)
    {
        // Composition: layer by layer.
        services.AddApplication();
        services.AddInfrastructure(Configuration);

        // FE-MNT-001: maintenance window reported by GET /api/v1/system/status (section "Maintenance"; off when missing).
        services.Configure<SpocOrbit.Platform.Application.Configuration.MaintenanceOptions>(
            Configuration.GetSection(SpocOrbit.Platform.Application.Configuration.MaintenanceOptions.SectionName));

        // DG-CRAWL-002: weekly crawl scheduler worker (host-level; toggle via "Crawler:Scheduler:Enabled").
        services.Configure<CrawlSchedulerOptions>(Configuration.GetSection(CrawlSchedulerOptions.SectionName));
        if (Configuration.GetValue<bool?>($"{CrawlSchedulerOptions.SectionName}:Enabled") ?? true)
        {
            services.AddHostedService<CrawlSchedulerWorker>();
        }

        // DG-CRAWL-003: safe HTTP crawler runner worker.
        services.Configure<CrawlRunnerOptions>(Configuration.GetSection(CrawlRunnerOptions.SectionName));
        if (Configuration.GetValue<bool?>($"{CrawlRunnerOptions.SectionName}:Enabled") ?? true)
        {
            services.AddHostedService<CrawlRunnerWorker>();
        }

        // DG-ON-003: page-facts extraction worker (toggle via "Extraction:PageFacts:Enabled"; in-code defaults apply when unset).
        services.Configure<PageFactsExtractionOptions>(Configuration.GetSection(PageFactsExtractionOptions.SectionName));
        if (Configuration.GetValue<bool?>($"{PageFactsExtractionOptions.SectionName}:Enabled") ?? true)
        {
            services.AddHostedService<PageFactsExtractionWorker>();
        }

        // DG-ON-005: metadata and heading analysis worker (toggle via "Analysis:Metadata:Enabled"; tunables come from the MetadataAnalysisOptions singleton).
        if (Configuration.GetValue<bool?>($"{SpocOrbit.Platform.Application.Configuration.MetadataAnalysisOptions.SectionName}:Enabled") ?? true)
        {
            services.AddHostedService<MetadataAnalysisWorker>();
        }

        // DG-ON-006: content quality analysis worker (toggle via "Analysis:Content:Enabled"; tunables come from the ContentAnalysisOptions singleton).
        if (Configuration.GetValue<bool?>($"{SpocOrbit.Platform.Application.Configuration.ContentAnalysisOptions.SectionName}:Enabled") ?? true)
        {
            services.AddHostedService<ContentAnalysisWorker>();
        }

        // DG-ON-007: link and image analysis worker (toggle via "Analysis:LinksImages:Enabled"; limits and thresholds come from the LinksImagesOptions singleton).
        if (Configuration.GetValue<bool?>($"{SpocOrbit.Platform.Application.Configuration.LinksImagesOptions.SectionName}:Enabled") ?? true)
        {
            services.AddHostedService<LinksImagesWorker>();
        }

        // BE-ON-009: structured data worker (toggle via "Analysis:StructuredData:Enabled"; limits come from the StructuredDataOptions singleton).
        if (Configuration.GetValue<bool?>($"{SpocOrbit.Platform.Application.Configuration.StructuredDataOptions.SectionName}:Enabled") ?? true)
        {
            services.AddHostedService<StructuredDataWorker>();
        }

        // DG-ON-012: page performance audit worker (toggle via "Analysis:Performance:Enabled"; limits and provider settings come from the PerformanceOptions singleton).
        if (Configuration.GetValue<bool?>($"{SpocOrbit.Platform.Application.Configuration.PerformanceOptions.SectionName}:Enabled") ?? true)
        {
            services.AddHostedService<PerformanceAuditWorker>();
        }

        // BE-ON-010: cannibalization analysis worker (toggle via "Analysis:Cannibalization:Enabled"; thresholds come from the CannibalizationOptions singleton).
        if (Configuration.GetValue<bool?>($"{SpocOrbit.Platform.Application.Configuration.CannibalizationOptions.SectionName}:Enabled") ?? true)
        {
            services.AddHostedService<CannibalizationWorker>();
        }

        // BE-ON-008: sitemap validation worker (toggle via "Analysis:Sitemap:Enabled"; limits come from the SitemapAuditOptions singleton).
        if (Configuration.GetValue<bool?>($"{SpocOrbit.Platform.Application.Configuration.SitemapAuditOptions.SectionName}:Enabled") ?? true)
        {
            services.AddHostedService<SitemapAuditWorker>();
        }

        // DG-ON-XXX: automatic post-crawl analyses worker (toggle via "Analysis:PostCrawl:Enabled"; tunables come from the PostCrawlAnalysisOptions singleton).
        if (Configuration.GetValue<bool?>($"{SpocOrbit.Platform.Application.Configuration.PostCrawlAnalysisOptions.SectionName}:Enabled") ?? true)
        {
            services.AddHostedService<PostCrawlAnalysisWorker>();
        }

        // BE-FIX-002: fix verification runner (toggle via "Verification:Enabled"; limits come from the VerificationOptions singleton).
        if (Configuration.GetValue<bool?>("Verification:Enabled") ?? true)
        {
            services.AddHostedService<VerificationRunnerWorker>();
        }

        // BE-BILL-002: reconciles checkout sessions whose provider webhook was lost (toggle via "Billing:Reconciliation:Enabled").
        services.Configure<BillingReconciliationOptions>(Configuration.GetSection(BillingReconciliationOptions.SectionName));
        if (Configuration.GetValue<bool?>($"{BillingReconciliationOptions.SectionName}:Enabled") ?? true)
        {
            services.AddHostedService<BillingReconciliationWorker>();
        }


        // DG-ON-013 F2: failed audit-notification retry and audit retention cleanup (toggle via "Audit:Maintenance:Enabled"; cleanup itself is off unless "Audit:Maintenance:CleanupEnabled").
        services.Configure<AuditMaintenanceOptions>(Configuration.GetSection(AuditMaintenanceOptions.SectionName));
        if (Configuration.GetValue<bool?>($"{AuditMaintenanceOptions.SectionName}:Enabled") ?? true)
        {
            services.AddHostedService<AuditMaintenanceWorker>();
        }

        // DG-ON-014: generates queued On-Page reports (toggle via "OnPageReports:Worker:Enabled"; defaults apply when the section is absent).
        services.Configure<OnPageReportOptions>(Configuration.GetSection(OnPageReportOptions.SectionName));
        if (Configuration.GetValue<bool?>($"{OnPageReportOptions.SectionName}:Enabled") ?? true)
        {
            services.AddHostedService<OnPageReportWorker>();
        }

        // BE-ON-015: publishes approved CMS changes (toggle via "Cms:Worker:Enabled"; the whole feature is switched with "Cms:Enabled"; defaults apply when absent).
        services.Configure<CmsPublishOptions>(Configuration.GetSection(CmsPublishOptions.SectionName));
        if (Configuration.GetValue<bool?>($"{CmsPublishOptions.SectionName}:Enabled") ?? true)
        {
            services.AddHostedService<CmsPublishWorker>();
        }

        // Web/API concerns (grouped in BuilderExtensions partials).
        services.AddApiControllers();
        services.AddApiVersioningConfiguration();
        services.AddOpenApiDocumentation();
        services.AddJwtAuthentication(Configuration);
        services.AddCorsConfiguration(Configuration);
        services.AddRateLimitingConfiguration(Configuration);
        services.AddWebServices();
        services.AddApiMiddlewares();
    }

    public async Task ConfigureAsync(WebApplication app)
    {
        // Run database migrations on startup (configurable).
        var dbOptions = app.Services.GetRequiredService<IOptions<DatabaseOptions>>().Value;
        if (dbOptions.RunMigrationsOnStartup)
        {
            using var scope = app.Services.CreateScope();
            await scope.ServiceProvider.GetRequiredService<IDatabaseMigrator>().MigrateAsync();
        }

        // HTTP pipeline.
        app.UseSerilogRequestLogging();
        app.UseExceptionMiddleware();
        app.UseCorrelationIdMiddleware();
        app.UseSecurityHeadersMiddleware();

        app.UseSwaggerDocumentation();
        // In Development the SPA talks to the API over http through the Vite proxy; redirecting
        // to https here would 307 the proxied calls to another origin and drop the auth cookies.
        if (!app.Environment.IsDevelopment())
        {
            // DG-LAUNCH-001: HSTS tells browsers to remember "always use HTTPS for this host" —
            // dev is excluded for the same http-proxy reason as the redirect above.
            app.UseHsts();
            app.UseHttpsRedirection();
        }
        app.UseCors(SpocOrbit.Platform.WebApi.Extensions.BuilderExtensions.CorsPolicyName);
        app.UseAuthentication();
        app.UseAuthorization();
        // Must come after UseAuthentication/UseAuthorization: the rate limiter partitions by the
        // authenticated user id when present, which isn't populated until here.
        app.UseRateLimitingMiddleware();

        app.MapControllers();
        app.MapHealthEndpoints();
    }
}

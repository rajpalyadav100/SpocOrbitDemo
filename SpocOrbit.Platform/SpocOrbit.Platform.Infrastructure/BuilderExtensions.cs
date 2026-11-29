using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Application.Ports.Out;
using SpocOrbit.Platform.Application.Services;
using SpocOrbit.Platform.Domain.Abstractions;
using SpocOrbit.Platform.Infrastructure.Common;
using SpocOrbit.Platform.Infrastructure.Common.Configuration;
using SpocOrbit.Platform.Infrastructure.Common.Security;
using SpocOrbit.Platform.Infrastructure.HealthChecks;
using SpocOrbit.Platform.Infrastructure.Http.OAuth;
using SpocOrbit.Platform.Infrastructure.PersistentAdapters.SqlServer;
using SpocOrbit.Platform.Infrastructure.PersistentAdapters.SqlServer.Migrations;
using SpocOrbit.Platform.Infrastructure.Repositories;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Primitives;

namespace SpocOrbit.Platform.Infrastructure;

/// <summary>
/// Registers everything the Infrastructure layer owns: options binding, SQL Server access,
/// migrations, repositories, security services, OAuth providers and the auth service.
/// </summary>
public static class BuilderExtensions
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        // Map snake_case columns to PascalCase properties for all Dapper queries.
        Dapper.DefaultTypeMap.MatchNamesWithUnderscores = true;

        services.Configure<DatabaseOptions>(configuration.GetSection(DatabaseOptions.SectionName));
        services.Configure<JwtOptions>(configuration.GetSection(JwtOptions.SectionName));
        services.Configure<AuthServiceOptions>(configuration.GetSection(AuthServiceOptions.SectionName));
        services.Configure<OAuthOptions>(configuration.GetSection(OAuthOptions.SectionName));
        // DG-CRAWL-003: crawler resource limits as a plain singleton (no Options dependency in Application).
        services.AddSingleton(configuration
            .GetSection(SpocOrbit.Platform.Application.Configuration.CrawlerOptions.SectionName)
            .Get<SpocOrbit.Platform.Application.Configuration.CrawlerOptions>()
            ?? new SpocOrbit.Platform.Application.Configuration.CrawlerOptions());
        // DG-SEO-002: AI copy assistant settings, same plain-singleton pattern as CrawlerOptions.
        services.AddSingleton(configuration
            .GetSection(SpocOrbit.Platform.Application.Configuration.SeoAiOptions.SectionName)
            .Get<SpocOrbit.Platform.Application.Configuration.SeoAiOptions>()
            ?? new SpocOrbit.Platform.Application.Configuration.SeoAiOptions());
        // DG-A11Y-001: accessibility scanner settings.
        services.AddSingleton(configuration
            .GetSection(SpocOrbit.Platform.Application.Configuration.AccessibilityOptions.SectionName)
            .Get<SpocOrbit.Platform.Application.Configuration.AccessibilityOptions>()
            ?? new SpocOrbit.Platform.Application.Configuration.AccessibilityOptions());
        // BE-PROB-001: problem dashboard tunables (every default works without any setting).
        services.AddSingleton(configuration
            .GetSection(SpocOrbit.Platform.Application.Configuration.ProblemsOptions.SectionName)
            .Get<SpocOrbit.Platform.Application.Configuration.ProblemsOptions>()
            ?? new SpocOrbit.Platform.Application.Configuration.ProblemsOptions());
        // BE-FIX-002: verification limits and runner gate (every default works without any setting).
        services.AddSingleton(configuration
            .GetSection(SpocOrbit.Platform.Application.Configuration.VerificationOptions.SectionName)
            .Get<SpocOrbit.Platform.Application.Configuration.VerificationOptions>()
            ?? new SpocOrbit.Platform.Application.Configuration.VerificationOptions());
        services.AddMemoryCache();
        services.AddSingleton<IProblemSummaryCache, SpocOrbit.Platform.Infrastructure.Common.Caching.ProblemSummaryCache>();
        // BE-DASH-001: main dashboard tunables (every default works without any setting) and its short-lived aggregate cache.
        services.AddSingleton(configuration
            .GetSection(SpocOrbit.Platform.Application.Configuration.DashboardOptions.SectionName)
            .Get<SpocOrbit.Platform.Application.Configuration.DashboardOptions>()
            ?? new SpocOrbit.Platform.Application.Configuration.DashboardOptions());
        services.AddSingleton<IDashboardCache, SpocOrbit.Platform.Infrastructure.Common.Caching.DashboardCache>();
        // DG-MON-002: email + reporting settings, same plain-singleton pattern.
        services.AddSingleton(configuration
            .GetSection(SpocOrbit.Platform.Application.Configuration.EmailOptions.SectionName)
            .Get<SpocOrbit.Platform.Application.Configuration.EmailOptions>()
            ?? new SpocOrbit.Platform.Application.Configuration.EmailOptions());
        services.AddSingleton(configuration
            .GetSection(SpocOrbit.Platform.Application.Configuration.ReportingOptions.SectionName)
            .Get<SpocOrbit.Platform.Application.Configuration.ReportingOptions>()
            ?? new SpocOrbit.Platform.Application.Configuration.ReportingOptions());

        // Persistence
        services.AddSingleton<IDbConnectionFactory, SqlConnectionFactory>();
        services.AddScoped<DapperDataAccess>();
        services.AddScoped<IRepositoryContainer, RepositoryContainer>();
        services.AddScoped<IDatabaseMigrator, SqlScriptMigrator>();

        // Repositories
        services.AddScoped<IUserRepository, UserRepository>();
        services.AddScoped<IOrganizationRepository, OrganizationRepository>();
        services.AddScoped<IRefreshTokenRepository, RefreshTokenRepository>();
        services.AddScoped<IPasswordResetTokenRepository, PasswordResetTokenRepository>();
        services.AddScoped<IEmailVerificationTokenRepository, EmailVerificationTokenRepository>(); // AUTH-002
        services.AddScoped<IExternalLoginRepository, ExternalLoginRepository>();
        services.AddScoped<IPlanRepository, PlanRepository>();
        services.AddScoped<IUsageRepository, UsageRepository>();
        services.AddScoped<IWebsiteRepository, WebsiteRepository>();
        services.AddScoped<IWebsiteVerificationRepository, WebsiteVerificationRepository>();
        services.AddScoped<ICrawlJobRepository, CrawlJobRepository>();
        services.AddScoped<ICrawlScheduleRepository, CrawlScheduleRepository>();
        services.AddScoped<ICrawlPageRepository, CrawlPageRepository>();
        services.AddScoped<ICrawlConfigurationRepository, CrawlConfigurationRepository>(); // DG-ON-002
        services.AddScoped<ICrawlRunRepository, CrawlRunRepository>(); // DG-ON-002
        services.AddScoped<IHostRateGate, HostRateGateRepository>(); // GAP-15
        services.AddScoped<IHostRateSlotMaintenanceService, HostRateSlotMaintenanceService>(); // GAP-25: stale slot cleanup
        services.AddScoped<IPostCrawlRunRepository, PostCrawlRunRepository>(); // DG-ON-XXX
        services.AddScoped<ICrawlSettingsRepository, CrawlSettingsRepository>(); // DG-ON-017
        services.AddScoped<IPageFactsRepository, PageFactsRepository>(); // DG-ON-003
        services.AddScoped<ITechnicalSeoRepository, TechnicalSeoRepository>(); // DG-ON-004
        services.AddScoped<IMetadataAnalysisRepository, MetadataAnalysisRepository>(); // DG-ON-005
        services.AddScoped<IContentAnalysisRepository, ContentAnalysisRepository>(); // DG-ON-006
        services.AddScoped<IKeywordMappingRepository, KeywordMappingRepository>(); // BE-ON-010
        services.AddScoped<ICannibalizationRepository, CannibalizationRepository>(); // BE-ON-010
        services.AddScoped<IKeywordMetricsProvider, NullKeywordMetricsProvider>(); // BE-ON-010: no provider integrated; metrics stay unavailable
        services.AddScoped<ILinksImagesRepository, LinksImagesRepository>(); // DG-ON-007
        services.AddScoped<ISitemapAuditRepository, SitemapAuditRepository>(); // BE-ON-008
        services.AddScoped<IStructuredDataRepository, StructuredDataRepository>(); // BE-ON-009
        services.AddScoped<IAuditIssueRunStatusRepository, AuditIssueRunStatusRepository>(); // GAP-10
        services.AddScoped<ISeoFindingRepository, SeoFindingRepository>();
        services.AddScoped<IAccessibilityFindingRepository, AccessibilityFindingRepository>();
        services.AddScoped<IAccessibilityRuleRepository, AccessibilityRuleRepository>();
        services.AddScoped<IAccessibilityPageRepository, AccessibilityPageRepository>();
        services.AddScoped<SpocOrbit.Platform.Application.Accessibility.IAccessibilityRuleCatalog,
            SpocOrbit.Platform.Application.Accessibility.AccessibilityRuleCatalog>();
        services.AddScoped<IProblemRepository, ProblemRepository>();
        services.AddScoped<IDashboardRepository, DashboardRepository>(); // BE-DASH-001
        services.AddScoped<IFixRepository, FixRepository>();
        services.AddScoped<IFixCenterRepository, FixCenterRepository>();
        services.AddScoped<IVerificationRunRepository, VerificationRunRepository>();
        services.AddScoped<ICrawlComparisonRepository, CrawlComparisonRepository>();
        services.AddScoped<INotificationPreferenceRepository, NotificationPreferenceRepository>();
        services.AddScoped<IReportingRepository, ReportingRepository>();
        // UTH-001: Email:Provider = "Smtp" sends through an SMTP server; anything else keeps the Postmark HTTP sender.
        if (string.Equals(configuration["Email:Provider"], "Smtp", StringComparison.OrdinalIgnoreCase))
        {
            services.AddSingleton<SpocOrbit.Platform.Application.Ports.Out.IEmailSender,
                SpocOrbit.Platform.Infrastructure.ExternalServices.Email.SmtpEmailSender>();
        }
        else
        {
            // DG-MON-002: email sender — same HttpClient-based pattern as HttpSeoCopyAssistant.
            services.AddHttpClient<SpocOrbit.Platform.Application.Ports.Out.IEmailSender,
                    SpocOrbit.Platform.Infrastructure.ExternalServices.Email.PostmarkEmailSender>((sp, client) =>
                {
                    var emailOptions = sp.GetRequiredService<SpocOrbit.Platform.Application.Configuration.EmailOptions>();
                    if (!string.IsNullOrWhiteSpace(emailOptions.ApiUrl) && Uri.TryCreate(emailOptions.ApiUrl.TrimEnd('/') + "/", UriKind.Absolute, out var baseUri))
                        client.BaseAddress = baseUri;
                    client.Timeout = TimeSpan.FromSeconds(emailOptions.TimeoutSeconds);
                });
        }

        // BE-FIX-BILL-001: payment provider. Keys come from user-secrets / env / Key Vault, never appsettings.
        // BE-BILL-002: Razorpay is the only active provider; the Stripe provider is kept but registered only when Billing:Providers:Stripe:Enabled is true.
        var billingConfig = configuration
            .GetSection(SpocOrbit.Platform.Application.Configuration.BillingOptions.SectionName)
            .Get<SpocOrbit.Platform.Application.Configuration.BillingOptions>()
            ?? new SpocOrbit.Platform.Application.Configuration.BillingOptions();
        services.AddSingleton(billingConfig);
        if (string.Equals(configuration["Billing:Provider"], "fake", StringComparison.OrdinalIgnoreCase))
        {
            // BUG-BILL-001: local-development stand-in; refuses to build in any other environment.
            services.AddSingleton<SpocOrbit.Platform.Application.Ports.Out.IBillingProvider>(sp =>
                sp.GetRequiredService<Microsoft.Extensions.Hosting.IHostEnvironment>().IsDevelopment()
                    ? new SpocOrbit.Platform.Infrastructure.ExternalServices.Billing.FakeBillingProvider(
                        sp.GetRequiredService<SpocOrbit.Platform.Application.Configuration.BillingOptions>())
                    : throw new InvalidOperationException("Billing:Provider 'fake' is only allowed in the Development environment."));
        }
        else if (billingConfig.IsRazorpayActive)
        {
            services.AddSingleton<SpocOrbit.Platform.Application.Ports.Out.IRazorpaySignatureVerifier,
                SpocOrbit.Platform.Infrastructure.ExternalServices.Billing.RazorpaySignatureVerifier>();
            services.AddHttpClient<SpocOrbit.Platform.Application.Ports.Out.IBillingProvider,
                    SpocOrbit.Platform.Infrastructure.ExternalServices.Billing.RazorpayBillingProvider>((sp, client) =>
                {
                    var billingOptions = sp.GetRequiredService<SpocOrbit.Platform.Application.Configuration.BillingOptions>();
                    var apiBase = billingOptions.Providers.Razorpay.ApiBaseUrl;
                    if (!string.IsNullOrWhiteSpace(apiBase) && Uri.TryCreate(apiBase.TrimEnd('/') + "/", UriKind.Absolute, out var baseUri))
                        client.BaseAddress = baseUri;
                    client.Timeout = TimeSpan.FromSeconds(billingOptions.TimeoutSeconds);
                });
        }
        else if (billingConfig.Providers.Stripe.Enabled
                 && string.Equals(billingConfig.ActiveProvider, "Stripe", StringComparison.OrdinalIgnoreCase))
        {
            services.AddHttpClient<SpocOrbit.Platform.Application.Ports.Out.IBillingProvider,
                    SpocOrbit.Platform.Infrastructure.ExternalServices.Billing.StripeBillingProvider>((sp, client) =>
                {
                    var billingOptions = sp.GetRequiredService<SpocOrbit.Platform.Application.Configuration.BillingOptions>();
                    if (!string.IsNullOrWhiteSpace(billingOptions.ApiUrl) && Uri.TryCreate(billingOptions.ApiUrl.TrimEnd('/') + "/", UriKind.Absolute, out var baseUri))
                        client.BaseAddress = baseUri;
                    client.Timeout = TimeSpan.FromSeconds(billingOptions.TimeoutSeconds);
                });
        }
        else
        {
            throw new InvalidOperationException(
                "No billing provider is active. Set Billing:ActiveProvider to Razorpay (Providers:Razorpay:Enabled) or enable Stripe explicitly (Providers:Stripe:Enabled).");
        }
        services.AddScoped<IBillingRepository, BillingRepository>();
        services.AddHostedService<SpocOrbit.Platform.Infrastructure.Common.Configuration.BillingPriceStartupCheck>(); // BUG-BILL-001

        // Cross-cutting
        services.AddSingleton<IClock, SystemClock>();

        // Security
        services.AddSingleton<IPasswordHasher, Pbkdf2PasswordHasher>();
        services.AddScoped<IJwtTokenService, JwtTokenService>();
        services.AddSingleton<ITokenGenerator, TokenGenerator>();

        // Auth use-cases
        services.AddScoped<IAuthService, AuthService>();
        services.AddScoped<IOrganizationService, OrganizationService>();
        services.AddScoped<IPlanService, PlanService>();
        services.AddScoped<IBillingService, BillingService>(); // BE-FIX-BILL-001
        services.AddScoped<IEntitlementService, EntitlementService>();
        services.AddScoped<IOnPageUsageMeter, OnPageUsageMeter>(); // GAP-14
        services.AddScoped<IWebsiteService, WebsiteService>();
        services.AddScoped<IWebsiteVerificationService, WebsiteVerificationService>();
        services.AddScoped<ICrawlService, CrawlService>();
        services.AddScoped<ICrawlConfigurationService, CrawlConfigurationService>(); // DG-ON-002
        services.AddScoped<ICrawlHistoryService, CrawlHistoryService>(); // DG-ON-002
        services.AddScoped<IPageFactsService, PageFactsService>(); // DG-ON-003
        services.AddScoped<IPageFactsExtractionService, PageFactsExtractionService>(); // DG-ON-003
        services.AddScoped<ICrawlSchedulerService, CrawlSchedulerService>();
        services.AddScoped<ICrawlExecutionService, CrawlExecutionService>();
        // DG-ON-XXX: automatic On-Page analyses after every completed crawl; tunables are a plain singleton ("Analysis:PostCrawl").
        services.AddSingleton(configuration
            .GetSection(SpocOrbit.Platform.Application.Configuration.PostCrawlAnalysisOptions.SectionName)
            .Get<SpocOrbit.Platform.Application.Configuration.PostCrawlAnalysisOptions>()
            ?? new SpocOrbit.Platform.Application.Configuration.PostCrawlAnalysisOptions());
        services.AddScoped<IPostCrawlModuleStarter, PostCrawlModuleStarter>();
        services.AddScoped<IPostCrawlAnalysisService, PostCrawlAnalysisService>();
        services.AddScoped<IOnPageSettingsService, OnPageSettingsService>(); // DG-ON-017
        // DG-CRAWL-004: JavaScript rendering. Browser is a shared singleton (self-healing, disposed on shutdown).
        services.AddSingleton<IBrowserPageRenderer, SpocOrbit.Platform.Infrastructure.Common.Rendering.PlaywrightBrowserRenderer>();
        services.AddScoped<SpocOrbit.Platform.Infrastructure.Common.Rendering.PlaywrightPageFetcher>();
        services.AddScoped<IPageFetcherResolver, SpocOrbit.Platform.Infrastructure.Common.Rendering.PageFetcherResolver>();
        // DG-SEO-001: SEO rule engine — register every IRule, the engine, scanner and query service.
        foreach (var ruleType in typeof(SpocOrbit.Platform.Application.Seo.IRule).Assembly.GetTypes()
                     .Where(t => typeof(SpocOrbit.Platform.Application.Seo.IRule).IsAssignableFrom(t) && t is { IsClass: true, IsAbstract: false }))
        {
            services.AddScoped(typeof(SpocOrbit.Platform.Application.Seo.IRule), ruleType);
        }
        services.AddScoped<SpocOrbit.Platform.Application.Seo.ISeoRuleEngine, SpocOrbit.Platform.Application.Seo.SeoRuleEngine>();
        services.AddScoped<ISeoScanner, SeoScanner>();
        services.AddScoped<ISeoService, SeoService>();
        // DG-ON-004: Technical SEO rule engine. ITechnicalRule is separate from IRule on purpose: IRule implementations run during the
        // crawl, technical rules run on stored page facts only.
        foreach (var ruleType in typeof(SpocOrbit.Platform.Application.Seo.Technical.ITechnicalRule).Assembly.GetTypes()
                     .Where(t => typeof(SpocOrbit.Platform.Application.Seo.Technical.ITechnicalRule).IsAssignableFrom(t) && t is { IsClass: true, IsAbstract: false }))
        {
            services.AddScoped(typeof(SpocOrbit.Platform.Application.Seo.Technical.ITechnicalRule), ruleType);
        }
        services.AddScoped<SpocOrbit.Platform.Application.Seo.Technical.TechnicalRuleEngine>();
        services.AddScoped<ITechnicalSeoService, TechnicalSeoService>();
        // DG-ON-005: Metadata and Heading analysis. IMetadataRule is separate from IRule and ITechnicalRule on purpose; tunables are a plain
        // singleton (every default works without any setting), same pattern as VerificationOptions.
        services.AddSingleton(configuration
            .GetSection(SpocOrbit.Platform.Application.Configuration.MetadataAnalysisOptions.SectionName)
            .Get<SpocOrbit.Platform.Application.Configuration.MetadataAnalysisOptions>()
            ?? new SpocOrbit.Platform.Application.Configuration.MetadataAnalysisOptions());
        foreach (var ruleType in typeof(SpocOrbit.Platform.Application.Seo.Metadata.IMetadataRule).Assembly.GetTypes()
                     .Where(t => typeof(SpocOrbit.Platform.Application.Seo.Metadata.IMetadataRule).IsAssignableFrom(t) && t is { IsClass: true, IsAbstract: false }))
        {
            services.AddScoped(typeof(SpocOrbit.Platform.Application.Seo.Metadata.IMetadataRule), ruleType);
        }
        services.AddScoped<SpocOrbit.Platform.Application.Seo.Metadata.MetadataRuleEngine>();
        services.AddScoped<IMetadataAnalysisService, MetadataAnalysisService>();
        // DG-ON-006: Content Quality analysis. IContentRule is its own interface (auto-registered by scan); thresholds per page type come from
        // ContentAnalysisOptions ("Analysis:Content"), a plain singleton whose defaults work without any setting.
        services.AddSingleton(configuration
            .GetSection(SpocOrbit.Platform.Application.Configuration.ContentAnalysisOptions.SectionName)
            .Get<SpocOrbit.Platform.Application.Configuration.ContentAnalysisOptions>()
            ?? new SpocOrbit.Platform.Application.Configuration.ContentAnalysisOptions());
        foreach (var ruleType in typeof(SpocOrbit.Platform.Application.Seo.Content.IContentRule).Assembly.GetTypes()
                     .Where(t => typeof(SpocOrbit.Platform.Application.Seo.Content.IContentRule).IsAssignableFrom(t) && t is { IsClass: true, IsAbstract: false }))
        {
            services.AddScoped(typeof(SpocOrbit.Platform.Application.Seo.Content.IContentRule), ruleType);
        }
        services.AddScoped<SpocOrbit.Platform.Application.Seo.Content.ContentRuleEngine>();
        services.AddScoped<IContentAnalysisService, ContentAnalysisService>();
        // DG-ON-007: Link and Image analysis. ILinkImageRule is its own interface (auto-registered by scan); thresholds and processing limits come from
        // LinksImagesOptions ("Analysis:LinksImages"), a plain singleton whose defaults work without any setting. Validation reuses the SSRF-guarded fetcher
        // through IPageFetcherResolver and never creates its own HTTP client.
        services.AddSingleton(configuration
            .GetSection(SpocOrbit.Platform.Application.Configuration.LinksImagesOptions.SectionName)
            .Get<SpocOrbit.Platform.Application.Configuration.LinksImagesOptions>()
            ?? new SpocOrbit.Platform.Application.Configuration.LinksImagesOptions());
        foreach (var ruleType in typeof(SpocOrbit.Platform.Application.Seo.Links.ILinkImageRule).Assembly.GetTypes()
                     .Where(t => typeof(SpocOrbit.Platform.Application.Seo.Links.ILinkImageRule).IsAssignableFrom(t) && t is { IsClass: true, IsAbstract: false }))
        {
            services.AddScoped(typeof(SpocOrbit.Platform.Application.Seo.Links.ILinkImageRule), ruleType);
        }
        services.AddScoped<SpocOrbit.Platform.Application.Seo.Links.LinkImageRuleEngine>();
        services.AddScoped<LinkImageValidator>();
        services.AddScoped<ILinksImagesService, LinksImagesService>();
        // BE-ON-008: sitemap validation. Settings come from SitemapAuditOptions ("Analysis:Sitemap"), a plain singleton whose defaults work without any setting.
        // Downloads reuse the SSRF-guarded ITextResourceFetcher; the rule evaluator is pure and needs no registration.
        services.AddSingleton(configuration
            .GetSection(SpocOrbit.Platform.Application.Configuration.SitemapAuditOptions.SectionName)
            .Get<SpocOrbit.Platform.Application.Configuration.SitemapAuditOptions>()
            ?? new SpocOrbit.Platform.Application.Configuration.SitemapAuditOptions());
        services.AddScoped<ISitemapAuditService, SitemapAuditService>();
        // BE-ON-009: structured data detection and validation. Parser limits and worker settings come from StructuredDataOptions ("Analysis:StructuredData"), a plain
        // singleton whose defaults work without any setting. Parsers, normalizer, catalog and evaluator are pure static code and need no registration; nothing is fetched.
        services.AddSingleton(configuration
            .GetSection(SpocOrbit.Platform.Application.Configuration.StructuredDataOptions.SectionName)
            .Get<SpocOrbit.Platform.Application.Configuration.StructuredDataOptions>()
            ?? new SpocOrbit.Platform.Application.Configuration.StructuredDataOptions());
        services.AddScoped<IStructuredDataService, StructuredDataService>();
        // BE-ON-010: keyword mapping and cannibalization signals. Thresholds come from CannibalizationOptions ("Analysis:Cannibalization"), a plain
        // singleton whose defaults work without any setting. The worker is registered in WebApi/Startup.cs.
        services.AddSingleton(configuration
            .GetSection(SpocOrbit.Platform.Application.Configuration.CannibalizationOptions.SectionName)
            .Get<SpocOrbit.Platform.Application.Configuration.CannibalizationOptions>()
            ?? new SpocOrbit.Platform.Application.Configuration.CannibalizationOptions());
        services.AddScoped<IKeywordMappingService, KeywordMappingService>();
        services.AddScoped<ICannibalizationService, CannibalizationService>();
        // BE-ON-011: page recommendations, AI-assisted drafting and settings. Non-secret limits come from RecommendationAiOptions ("RecommendationAi", all
        // defaulted); the provider endpoint/key/model are reused from SeoAiOptions. The AI client is the only outbound call and never throws to the host.
        services.AddScoped<IRecommendationRepository, RecommendationRepository>();
        services.AddScoped<IRecommendationSettingsRepository, RecommendationSettingsRepository>();
        services.AddScoped<IAiUsageRepository, AiUsageRepository>();
        services.AddScoped<IRecommendationRequestRepository, RecommendationRequestRepository>(); // GAP-31: Idempotency-Key claims for recommendation writes
        services.AddSingleton(configuration
            .GetSection(SpocOrbit.Platform.Application.Configuration.RecommendationAiOptions.SectionName)
            .Get<SpocOrbit.Platform.Application.Configuration.RecommendationAiOptions>()
            ?? new SpocOrbit.Platform.Application.Configuration.RecommendationAiOptions());
        // DG-AI-001: multiple AI providers (OpenAI, Gemini, Grok, DeepSeek, Claude, ...) behind the same IRecommendationAiClient seam. Providers come from
        // "AiProviders" (keys via user-secrets / AiProviders__Providers__{name}__ApiKey); with none configured the legacy "SeoAi" endpoint is used.
        services.AddSingleton(configuration
            .GetSection(SpocOrbit.Platform.Application.Configuration.AiProvidersOptions.SectionName)
            .Get<SpocOrbit.Platform.Application.Configuration.AiProvidersOptions>()
            ?? new SpocOrbit.Platform.Application.Configuration.AiProvidersOptions());
        services.AddSingleton<SpocOrbit.Platform.Infrastructure.ExternalServices.Ai.AiProviderCatalog>();
        services.AddHttpClient(SpocOrbit.Platform.Infrastructure.ExternalServices.Ai.OpenAiCompatibleChatProvider.HttpClientName,
            client => client.Timeout = Timeout.InfiniteTimeSpan); // the router applies the per-provider timeout
        services.AddSingleton<SpocOrbit.Platform.Infrastructure.ExternalServices.Ai.IAiChatProvider, SpocOrbit.Platform.Infrastructure.ExternalServices.Ai.OpenAiCompatibleChatProvider>();
        services.AddSingleton<SpocOrbit.Platform.Infrastructure.ExternalServices.Ai.IAiChatProvider, SpocOrbit.Platform.Infrastructure.ExternalServices.Ai.AnthropicChatProvider>();
        services.AddSingleton<IRecommendationAiClient, SpocOrbit.Platform.Infrastructure.ExternalServices.Ai.AiProviderRouter>();
        // DG-ON-012: page performance and Core Web Vitals. Worker/provider settings come from PerformanceOptions ("Analysis:Performance", all defaulted); the
        // PageSpeed API key is a secret (user-secrets / Analysis__Performance__ApiKey). The provider is the only outbound call and never throws to the host.
        services.AddScoped<IPerformanceRepository, PerformanceRepository>();
        services.AddSingleton(configuration
            .GetSection(SpocOrbit.Platform.Application.Configuration.PerformanceOptions.SectionName)
            .Get<SpocOrbit.Platform.Application.Configuration.PerformanceOptions>()
            ?? new SpocOrbit.Platform.Application.Configuration.PerformanceOptions());
        services.AddHttpClient<IPagePerformanceProvider, SpocOrbit.Platform.Infrastructure.ExternalServices.Seo.HttpPageSpeedProvider>((sp, client) =>
            {
                var perfOptions = sp.GetRequiredService<SpocOrbit.Platform.Application.Configuration.PerformanceOptions>();
                client.Timeout = TimeSpan.FromSeconds(Math.Max(10, perfOptions.ProviderTimeoutSeconds));
                client.MaxResponseContentBufferSize = 10 * 1024 * 1024; // size cap: a PageSpeed response is far smaller
            });
        services.AddScoped<IPerformanceService, PerformanceService>();
        // DG-ON-012 Flow 2: page-wise fix plans, re-audit and before/after comparison (reuses the Flow 1 audit service and provider).
        services.AddScoped<IPerformanceFixPlanRepository, PerformanceFixPlanRepository>();
        services.AddScoped<IPerformanceFixPlanService, PerformanceFixPlanService>();
        services.AddScoped<IPerformanceComparisonService, PerformanceComparisonService>();
        // DG-ON-013 Flow 1: audit snapshots, history, snapshot comparison and issue lifecycle.
        services.AddScoped<IAuditSnapshotRepository, AuditSnapshotRepository>();
        services.AddScoped<IAuditHistoryRepository, AuditHistoryRepository>();
        services.AddScoped<IAuditSnapshotService, AuditSnapshotService>();
        services.AddScoped<IAuditHistoryService, AuditHistoryService>();
        // GAP-18: one issue status workflow, owned by the audit history service; module services depend on the narrow port.
        services.AddScoped<IIssueStatusRepository, IssueStatusRepository>();
        services.AddScoped<IIssueStatusService>(sp => sp.GetRequiredService<IAuditHistoryService>());
        // DG-ON-013 Flow 2: recurring audit schedules, audit notifications and retention/cleanup.
        services.AddScoped<IAuditScheduleRepository, AuditScheduleRepository>();
        services.AddScoped<IAuditNotificationRepository, AuditNotificationRepository>();
        services.AddScoped<IAuditRetentionRepository, AuditRetentionRepository>();
        services.AddScoped<IAuditScheduleService, AuditScheduleService>();
        services.AddScoped<IAuditNotificationService, AuditNotificationService>();
        services.AddScoped<IAuditRetentionService, AuditRetentionService>();
        // DG-ON-014 Flow 1: On-Page report configuration, aggregation, generation (PDF via the shared Playwright browser) and history.
        services.AddScoped<IOnPageReportRepository, OnPageReportRepository>();
        services.AddScoped<IOnPageReportDataService, OnPageReportDataService>();
        services.AddScoped<IOnPageReportService, OnPageReportService>();
        services.AddSingleton<IReportPdfRenderer, SpocOrbit.Platform.Infrastructure.Common.Rendering.PlaywrightReportPdfRenderer>();
        // DG-ON-014 Flow 2: export jobs, secure download and export-file retention. Settings come from OnPageReportExportOptions ("OnPageReports:Exports", all defaulted).
        services.AddSingleton(_ =>
        {
            var exportOptions = configuration
                .GetSection(SpocOrbit.Platform.Application.Configuration.OnPageReportExportOptions.SectionName)
                .Get<SpocOrbit.Platform.Application.Configuration.OnPageReportExportOptions>()
                ?? new SpocOrbit.Platform.Application.Configuration.OnPageReportExportOptions();
            // The links in report emails point at the web app: default to the auth frontend URL.
            if (string.IsNullOrWhiteSpace(exportOptions.FrontendUrl)) exportOptions.FrontendUrl = configuration["Auth:FrontendUrl"] ?? string.Empty;
            return exportOptions;
        });
        services.AddScoped<IOnPageReportNotifier, OnPageReportNotifier>();
        services.AddScoped<IOnPageReportExportRepository, OnPageReportExportRepository>();
        services.AddScoped<IOnPageReportExportService, OnPageReportExportService>();

        // BE-ON-015: CMS change application. Non-secret settings come from CmsOptions ("Cms", all defaulted); credentials are resolved by reference through
        // ISecretStore (configuration keys "Cms:Credentials:<ref>" supplied by user-secrets, environment variables or the Key Vault configuration provider).
        services.AddSingleton(configuration
            .GetSection(SpocOrbit.Platform.Application.Configuration.CmsOptions.SectionName)
            .Get<SpocOrbit.Platform.Application.Configuration.CmsOptions>()
            ?? new SpocOrbit.Platform.Application.Configuration.CmsOptions());
        services.AddScoped<ICmsConnectionRepository, CmsConnectionRepository>();
        services.AddScoped<ICmsChangeRepository, CmsChangeRepository>();
        services.AddScoped<ICmsAuditRepository, CmsAuditRepository>();
        services.AddScoped<ISecretStore, SpocOrbit.Platform.Infrastructure.ExternalServices.Cms.ConfigurationSecretStore>();
        // The WordPress host is customer-supplied, so every connection (and DNS answer) goes through the SSRF guard; redirects are never followed.
        services.AddHttpClient<SpocOrbit.Platform.Infrastructure.ExternalServices.Cms.WordPressCmsAdapter>()
            .ConfigurePrimaryHttpMessageHandler(() => new System.Net.Http.SocketsHttpHandler
            {
                AllowAutoRedirect = false,
                AutomaticDecompression = System.Net.DecompressionMethods.All,
                ConnectTimeout = TimeSpan.FromSeconds(5),
                ConnectCallback = SpocOrbit.Platform.Infrastructure.Common.Net.SsrfGuard.ConnectGuardedAsync
            });
        services.AddScoped<ICmsProviderAdapter>(sp => sp.GetRequiredService<SpocOrbit.Platform.Infrastructure.ExternalServices.Cms.WordPressCmsAdapter>());
        services.AddScoped<SpocOrbit.Platform.Application.Cms.CmsProviderRegistry>();
        services.AddScoped<ICmsConnectionService, CmsConnectionService>();
        services.AddScoped<ICmsChangeService, CmsChangeService>();
        services.AddScoped<IRecommendationService, RecommendationService>();
        services.AddScoped<IRecommendationAiService, RecommendationAiService>();
        services.AddScoped<IRecommendationSettingsService, RecommendationSettingsService>();
        services.AddScoped<SpocOrbit.Platform.Application.Ports.In.IAccessibilityScanner,
            SpocOrbit.Platform.Application.Services.AccessibilityScanner>();
        services.AddScoped<SpocOrbit.Platform.Application.Ports.In.IAccessibilityService,
            SpocOrbit.Platform.Application.Services.AccessibilityService>();
        services.AddScoped<SpocOrbit.Platform.Application.Ports.In.IProblemService,
            SpocOrbit.Platform.Application.Services.ProblemService>();
        // BE-DASH-001: read-only dashboard aggregation over existing modules.
        services.AddScoped<SpocOrbit.Platform.Application.Ports.In.IDashboardService,
            SpocOrbit.Platform.Application.Services.DashboardService>();
        services.AddScoped<SpocOrbit.Platform.Application.Ports.In.IFixService,
            SpocOrbit.Platform.Application.Services.FixService>();
        services.AddScoped<SpocOrbit.Platform.Application.Ports.In.IFixCenterService,
            SpocOrbit.Platform.Application.Services.FixCenterService>();
        // BE-FIX-002: asynchronous verification (request, execute, resolve).
        services.AddScoped<SpocOrbit.Platform.Application.Ports.In.IVerificationService,
            SpocOrbit.Platform.Application.Services.VerificationService>();
        services.AddScoped<SpocOrbit.Platform.Application.Ports.In.IVerificationExecutionService,
            SpocOrbit.Platform.Application.Services.VerificationExecutionService>();
        services.AddScoped<SpocOrbit.Platform.Application.Ports.In.IProblemResolutionService,
            SpocOrbit.Platform.Application.Services.ProblemResolutionService>();
        services.AddScoped<SpocOrbit.Platform.Application.Ports.In.IRegressionEngine,
            SpocOrbit.Platform.Application.Services.RegressionEngineService>();
        services.AddScoped<SpocOrbit.Platform.Application.Ports.In.IReportingService,
            SpocOrbit.Platform.Application.Services.ReportingService>();
        services.AddScoped<SpocOrbit.Platform.Application.Ports.In.INotificationPreferenceService,
            SpocOrbit.Platform.Application.Services.NotificationPreferenceService>();
        // DG-SEO-002 / DG-AI-001: AI copy assistant — goes through the multi-provider AI router (route "SeoCopy").
        services.AddSingleton<SpocOrbit.Platform.Application.Ports.Out.ISeoCopyAssistant,
            SpocOrbit.Platform.Infrastructure.ExternalServices.Seo.HttpSeoCopyAssistant>();
        services.AddHttpClient<IWebsiteVerifier, SpocOrbit.Platform.Infrastructure.Common.Verification.HtmlMetaWebsiteVerifier>();
        services.AddHttpClient<SpocOrbit.Platform.Infrastructure.Common.Net.SafeHttpPageFetcher>()
            .ConfigurePrimaryHttpMessageHandler(() => new System.Net.Http.SocketsHttpHandler
            {
                AllowAutoRedirect = false,              // we validate every redirect ourselves (SSRF)
                AutomaticDecompression = System.Net.DecompressionMethods.All,
                ConnectTimeout = TimeSpan.FromSeconds(5),
                // DG-ON-002: validate and connect to the same resolved IP (closes the DNS-rebinding window).
                ConnectCallback = SpocOrbit.Platform.Infrastructure.Common.Net.SsrfGuard.ConnectGuardedAsync
            });
        // DG-ON-002: robots.txt / sitemap fetching shares the SSRF-guarded fetcher.
        services.AddScoped<ITextResourceFetcher>(sp =>
            sp.GetRequiredService<SpocOrbit.Platform.Infrastructure.Common.Net.SafeHttpPageFetcher>());

        // OAuth providers (Google / GitHub / Microsoft) + resolver
        services.AddHttpClient();
        services.AddScoped<IExternalAuthProvider, GoogleAuthProvider>();
        services.AddScoped<IExternalAuthProvider, GitHubAuthProvider>();
        services.AddScoped<IExternalAuthProvider, MicrosoftAuthProvider>();
        services.AddScoped<IExternalAuthProviderResolver, ExternalAuthProviderResolver>();

        // Health
        var connectionString = configuration.GetSection(DatabaseOptions.SectionName)["ConnectionString"] ?? string.Empty;
        services.AddHealthChecks()
            .AddSqlServer(connectionString, name: HealthCheckNames.Database, tags: new[] { "ready" });

        return services;
    }
}

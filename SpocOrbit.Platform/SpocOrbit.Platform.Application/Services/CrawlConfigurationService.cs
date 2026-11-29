using System.Text.Json;
using SpocOrbit.Platform.Application.Configuration;
using SpocOrbit.Platform.Application.Crawling;
using SpocOrbit.Platform.Application.Models.Crawl;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Application.Ports.Out;
using SpocOrbit.Platform.Domain.Constants;
using SpocOrbit.Platform.Domain.Entities.Crawling;
using SpocOrbit.Platform.Domain.Exceptions;

namespace SpocOrbit.Platform.Application.Services;

/// <summary>DG-ON-002: reads and saves the per-website crawl configuration (tenant-isolated, plan- and server-limit enforced).</summary>
public sealed class CrawlConfigurationService : ICrawlConfigurationService
{
    private const int MaxNameLength = 150;
    private const string DefaultName = "Default website crawl";

    private readonly ICrawlConfigurationRepository _configs;
    private readonly IWebsiteRepository _websites;
    private readonly IEntitlementService _entitlements;
    private readonly CrawlerOptions _options;

    public CrawlConfigurationService(
        ICrawlConfigurationRepository configs,
        IWebsiteRepository websites,
        IEntitlementService entitlements,
        CrawlerOptions options)
    {
        _configs = configs;
        _websites = websites;
        _entitlements = entitlements;
        _options = options;
    }

    public async Task<CrawlConfigurationDto> GetAsync(Guid organizationId, Guid websiteId, CancellationToken ct = default)
    {
        _ = await _websites.GetAsync(organizationId, websiteId, ct) ?? throw new NotFoundException("Website", websiteId);
        var row = await _configs.GetByWebsiteAsync(organizationId, websiteId, ct);
        var planMax = await PlanLimitLookup.MaxPagesPerWebsiteAsync(_entitlements, organizationId, ct);
        return ToDto(websiteId, row, planMax);
    }

    public async Task<CrawlConfigurationDto> SaveAsync(Guid organizationId, Guid websiteId, Guid? configurationId, Guid? actorUserId,
        SaveCrawlConfigurationInput input, CancellationToken ct = default)
    {
        var website = await _websites.GetAsync(organizationId, websiteId, ct) ?? throw new NotFoundException("Website", websiteId);
        var existing = await _configs.GetByWebsiteAsync(organizationId, websiteId, ct);

        // A supplied id must be this website's own configuration; anything else (other tenant, other website) is a 404.
        if (configurationId is { } requested && (existing is null || existing.Id != requested))
        {
            throw new NotFoundException("Crawl configuration", requested);
        }

        var planMax = await PlanLimitLookup.MaxPagesPerWebsiteAsync(_entitlements, organizationId, ct);
        var baseLimits = existing is null
            ? CrawlConfigurationRules.Defaults(_options, planMax)
            : new CrawlLimitsDto(existing.MaxPages, existing.MaxDepth, existing.TimeLimitSeconds, existing.MaxPageSizeBytes,
                existing.MaxConcurrency, existing.RequestsPerHostSecond);

        var candidate = new CrawlLimitsDto(
            input.Limits?.MaxPages ?? baseLimits.MaxPages,
            input.Limits?.MaxDepth ?? baseLimits.MaxDepth,
            input.Limits?.TimeLimitSeconds ?? baseLimits.TimeLimitSeconds,
            input.Limits?.MaxPageSizeBytes ?? baseLimits.MaxPageSizeBytes,
            input.Limits?.MaxConcurrency ?? baseLimits.MaxConcurrency,
            input.Limits?.RequestsPerHostSecond ?? baseLimits.RequestsPerHostSecond);

        var errors = CrawlConfigurationRules.ValidateLimits(candidate, _options, planMax);

        var name = input.Name?.Trim();
        if (name is { Length: > MaxNameLength })
        {
            errors["name"] = new[] { $"Name must be at most {MaxNameLength} characters." };
        }

        var (domains, domainErrors) = CrawlConfigurationRules.ValidateAllowedDomains(
            input.AllowedDomains ?? ReadList(existing?.AllowedDomainsJson), _options);
        Merge(errors, domainErrors);

        Uri.TryCreate(website.Url, UriKind.Absolute, out var site);
        var (seeds, seedErrors) = site is null
            ? ((IReadOnlyList<string>)Array.Empty<string>(), new Dictionary<string, string[]>())
            : CrawlConfigurationRules.ValidateSeedUrls(input.SeedUrls ?? ReadList(existing?.SeedUrlsJson), site, domains, _options);
        Merge(errors, seedErrors);

        // DG-ON-XXX: automatic post-crawl analyses. null keeps the saved selection; unknown codes are a 422.
        var postCrawlJson = existing?.PostCrawlModulesJson;
        if (input.PostCrawlAnalyses is { } selected)
        {
            var unknown = selected.Where(m => PostCrawlModules.Find(m) is null).ToList();
            if (unknown.Count > 0)
            {
                errors["postCrawlAnalyses"] = new[] { $"Unknown analysis: {string.Join(", ", unknown)}. Allowed: {string.Join(", ", PostCrawlModules.All)}." };
            }
            else
            {
                var chosen = selected.Select(PostCrawlModules.Find).ToHashSet();
                postCrawlJson = JsonSerializer.Serialize(PostCrawlModules.All.Where(chosen.Contains).ToList());
            }
        }

        if (errors.Count > 0)
        {
            throw new ValidationException(errors);
        }

        var config = new CrawlConfiguration
        {
            OrganizationId = organizationId,
            WebsiteId = websiteId,
            Name = string.IsNullOrEmpty(name) ? (existing?.Name ?? DefaultName) : name,
            MaxPages = candidate.MaxPages,
            MaxDepth = candidate.MaxDepth,
            TimeLimitSeconds = candidate.TimeLimitSeconds,
            MaxPageSizeBytes = candidate.MaxPageSizeBytes,
            MaxConcurrency = candidate.MaxConcurrency,
            RequestsPerHostSecond = candidate.RequestsPerHostSecond,
            DiscoverHomepage = input.Sources?.Homepage ?? existing?.DiscoverHomepage ?? true,
            DiscoverSitemap = input.Sources?.Sitemap ?? existing?.DiscoverSitemap ?? true,
            DiscoverSeedUrls = input.Sources?.SeedUrls ?? existing?.DiscoverSeedUrls ?? true,
            SeedUrlsJson = JsonSerializer.Serialize(seeds),
            AllowedDomainsJson = JsonSerializer.Serialize(domains),
            RespectRobotsTxt = input.Policy?.RespectRobotsTxt ?? existing?.RespectRobotsTxt ?? true,
            FollowRedirects = input.Policy?.FollowRedirects ?? existing?.FollowRedirects ?? true,
            RuleSetVersion = _options.RuleSetVersion,
            PostCrawlModulesJson = postCrawlJson,
            CreatedBy = actorUserId
        };
        if (existing is not null)
        {
            config.UseId(existing.Id);
        }

        await _configs.UpsertAsync(config, ct);

        var saved = await _configs.GetByWebsiteAsync(organizationId, websiteId, ct);
        return ToDto(websiteId, saved, planMax);
    }

    // ---- helpers ----

    private CrawlConfigurationDto ToDto(Guid websiteId, CrawlConfigurationRow? row, long? planMax)
    {
        var raw = row is null
            ? CrawlConfigurationRules.Defaults(_options, planMax)
            : new CrawlLimitsDto(row.MaxPages, row.MaxDepth, row.TimeLimitSeconds, row.MaxPageSizeBytes, row.MaxConcurrency, row.RequestsPerHostSecond);

        return new CrawlConfigurationDto(
            websiteId,
            row?.Id,
            row?.Name ?? DefaultName,
            CrawlConfigurationRules.Clamp(raw, _options, planMax),
            new CrawlSourcesDto(row?.DiscoverHomepage ?? true, row?.DiscoverSitemap ?? true, row?.DiscoverSeedUrls ?? true),
            ReadList(row?.SeedUrlsJson),
            ReadList(row?.AllowedDomainsJson),
            new CrawlPolicyDto(row?.RespectRobotsTxt ?? true, BlockPrivateNetworks: true, PreventSsrf: true, row?.FollowRedirects ?? true),
            row?.RuleSetVersion ?? _options.RuleSetVersion,
            CrawlConfigurationRules.Clamp(CrawlConfigurationRules.ServerMaximums(_options), _options, planMax),
            PostCrawlAnalysisService.ResolveModules(row?.PostCrawlModulesJson));
    }

    internal static IReadOnlyList<string> ReadList(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return Array.Empty<string>();
        }
        try
        {
            return JsonSerializer.Deserialize<List<string>>(json) ?? new List<string>();
        }
        catch (JsonException)
        {
            return Array.Empty<string>();
        }
    }

    private static void Merge(Dictionary<string, string[]> target, Dictionary<string, string[]> source)
    {
        foreach (var (key, value) in source)
        {
            target[key] = value;
        }
    }
}

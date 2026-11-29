using SpocOrbit.Platform.Application.Models.Websites;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Application.Ports.Out;
using SpocOrbit.Platform.Domain.Entities.Websites;
using SpocOrbit.Platform.Domain.Enum;
using SpocOrbit.Platform.Domain.Exceptions;

namespace SpocOrbit.Platform.Application.Services;

public sealed class WebsiteService : IWebsiteService
{
    public const string WebsiteFeature = "max_websites";

    private readonly IWebsiteRepository _websites;
    private readonly IEntitlementService _entitlements;

    public WebsiteService(IWebsiteRepository websites, IEntitlementService entitlements)
    {
        _websites = websites;
        _entitlements = entitlements;
    }

    public async Task<IReadOnlyList<WebsiteSummary>> ListAsync(Guid organizationId, bool includeArchived, CancellationToken ct = default)
    {
        var rows = await _websites.ListAsync(organizationId, includeArchived, ct);
        return rows.Select(ToSummary).ToList();
    }

    public async Task<WebsiteSummary> GetAsync(Guid organizationId, Guid websiteId, CancellationToken ct = default)
    {
        var row = await _websites.GetAsync(organizationId, websiteId, ct)
                  ?? throw new NotFoundException("Website", websiteId);
        return ToSummary(row);
    }

    public async Task<WebsiteSummary> CreateAsync(Guid organizationId, CreateWebsiteInput input, CancellationToken ct = default)
    {
        var name = (input.Name ?? string.Empty).Trim();
        if (name.Length == 0)
        {
            throw Invalid("name", "Website name is required.");
        }

        var url = NormalizeUrl(input.Url);

        if (await _websites.UrlExistsAsync(organizationId, url, null, ct))
        {
            throw new ConflictException("This URL is already being monitored in this workspace.");
        }

        // Enforce the plan's website entitlement server-side (throws EntitlementException -> 402).
        await _entitlements.EnsureWithinLimitAsync(organizationId, WebsiteFeature, 1, ct);

        var website = new Website
        {
            OrganizationId = organizationId,
            Name = name,
            Url = url,
            Status = WebsiteStatus.Active,
            VerificationStatus = WebsiteVerificationStatus.Pending
        };
        await _websites.AddAsync(website, ct);

        await _entitlements.RecordUsageAsync(organizationId, WebsiteFeature, 1, null, "website added", ct);

        var created = await _websites.GetAsync(organizationId, website.Id, ct)!;
        return ToSummary(created!);
    }

    public async Task<WebsiteSummary> UpdateAsync(Guid organizationId, Guid websiteId, UpdateWebsiteInput input, CancellationToken ct = default)
    {
        var row = await _websites.GetAsync(organizationId, websiteId, ct)
                  ?? throw new NotFoundException("Website", websiteId);

        var name = row.Name;
        var url = row.Url;
        var status = (WebsiteStatus)row.Status;
        var verification = (WebsiteVerificationStatus)row.VerificationStatus;

        if (input.Name is not null)
        {
            name = input.Name.Trim();
            if (name.Length == 0)
            {
                throw Invalid("name", "Website name cannot be empty.");
            }
        }

        if (input.Url is not null)
        {
            var newUrl = NormalizeUrl(input.Url);
            if (!string.Equals(newUrl, url, StringComparison.OrdinalIgnoreCase)
                && await _websites.UrlExistsAsync(organizationId, newUrl, websiteId, ct))
            {
                throw new ConflictException("This URL is already being monitored in this workspace.");
            }
            url = newUrl;
            verification = WebsiteVerificationStatus.Pending; // URL change requires re-verification.
        }

        if (input.Status is not null)
        {
            status = ParseStatus(input.Status);
        }

        await _websites.UpdateAsync(organizationId, websiteId, name, url, (int)status, (int)verification, ct);

        if (input.RenderMode is not null)
        {
            await _websites.UpdateRenderModeAsync(organizationId, websiteId, (int)ParseRenderMode(input.RenderMode), ct);
        }

        var updated = await _websites.GetAsync(organizationId, websiteId, ct)!;
        return ToSummary(updated!);
    }

    public async Task ArchiveAsync(Guid organizationId, Guid websiteId, CancellationToken ct = default)
    {
        var row = await _websites.GetAsync(organizationId, websiteId, ct)
                  ?? throw new NotFoundException("Website", websiteId);
        if ((WebsiteStatus)row.Status == WebsiteStatus.Archived)
        {
            return;
        }
        await _websites.UpdateAsync(organizationId, websiteId, row.Name, row.Url,
            (int)WebsiteStatus.Archived, row.VerificationStatus, ct);

        // Archiving frees an active slot; keep usage accurate/auditable.
        await _entitlements.RecordUsageAsync(organizationId, WebsiteFeature, -1, null, "website archived", ct);
    }

    public async Task DeleteAsync(Guid organizationId, Guid websiteId, CancellationToken ct = default)
    {
        var row = await _websites.GetAsync(organizationId, websiteId, ct)
                  ?? throw new NotFoundException("Website", websiteId);

        await _websites.DeleteAsync(organizationId, websiteId, ct);

        if ((WebsiteStatus)row.Status != WebsiteStatus.Archived)
        {
            await _entitlements.RecordUsageAsync(organizationId, WebsiteFeature, -1, null, "website deleted", ct);
        }
    }

    // ---- helpers ----

    /// <summary>Validates and normalizes a URL. Only absolute HTTPS URLs are accepted.</summary>
    public static string NormalizeUrl(string? raw)
    {
        var value = (raw ?? string.Empty).Trim();
        if (value.Length == 0)
        {
            throw Invalid("url", "Website URL is required.");
        }

        if (!Uri.TryCreate(value, UriKind.Absolute, out var uri))
        {
            throw Invalid("url", "Enter a valid absolute URL (e.g. https://example.com).");
        }

        if (uri.Scheme != Uri.UriSchemeHttps)
        {
            throw Invalid("url", "Only HTTPS URLs are supported.");
        }

        if (string.IsNullOrWhiteSpace(uri.Host) || !uri.Host.Contains('.'))
        {
            throw Invalid("url", "Enter a valid website host (e.g. https://example.com).");
        }

        // Canonical form without a trailing slash on the root path.
        var normalized = uri.GetLeftPart(UriPartial.Path).TrimEnd('/');
        return normalized.Length == 0 ? uri.GetLeftPart(UriPartial.Authority) : normalized;
    }

    private static WebsiteStatus ParseStatus(string status)
    {
        if (System.Enum.TryParse<WebsiteStatus>(status.Trim(), ignoreCase: true, out var parsed))
        {
            return parsed;
        }
        throw Invalid("status", "Status must be Active, Paused or Archived.");
    }

    private static WebsiteRenderMode ParseRenderMode(string mode)
    {
        if (System.Enum.TryParse<WebsiteRenderMode>(mode.Trim(), ignoreCase: true, out var parsed))
        {
            return parsed;
        }
        throw Invalid("renderMode", "Render mode must be Http or JavaScript.");
    }

    private static WebsiteSummary ToSummary(WebsiteRow r) => new(
        r.Id, r.Name, r.Url,
        ((WebsiteStatus)r.Status).ToString(),
        ((WebsiteVerificationStatus)r.VerificationStatus).ToString(),
        ((WebsiteRenderMode)r.RenderMode).ToString(),
        r.CreatedAt, r.UpdatedAt);

    private static WebsiteSummary ToSummary(Website w) => new(
        w.Id, w.Name, w.Url, w.Status.ToString(), w.VerificationStatus.ToString(),
        w.RenderMode.ToString(), w.CreatedAt, w.UpdatedAt);

    private static ValidationException Invalid(string field, string message) =>
        new(new Dictionary<string, string[]> { [field] = new[] { message } });
}

using Microsoft.Extensions.Logging;
using SpocOrbit.Platform.Application.Cms;
using SpocOrbit.Platform.Application.Configuration;
using SpocOrbit.Platform.Application.Models.Cms;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Application.Ports.Out;
using SpocOrbit.Platform.Domain.Abstractions;
using SpocOrbit.Platform.Domain.Constants;
using SpocOrbit.Platform.Domain.Enum;
using SpocOrbit.Platform.Domain.Exceptions;

namespace SpocOrbit.Platform.Application.Services;

/// <summary>
/// BE-ON-015: CMS connection management. Only non-secret metadata is stored; the credential is a reference resolved through <see cref="ISecretStore"/>.
/// Every operation is organization-scoped (a foreign connection or website is NotFound), gated by the "Cms:Enabled" switch and the plan feature
/// <see cref="FeatureCodes.OnPageCmsIntegration"/>, and audited. Connection tests run through the provider adapter (SSRF-guarded, size and time capped).
/// </summary>
public sealed class CmsConnectionService : ICmsConnectionService
{
    private readonly ICmsConnectionRepository _connections;
    private readonly ICmsAuditRepository _audit;
    private readonly IWebsiteRepository _websites;
    private readonly CmsProviderRegistry _providers;
    private readonly ISecretStore _secrets;
    private readonly IEntitlementService _entitlements;
    private readonly CmsOptions _options;
    private readonly IClock _clock;
    private readonly ILogger<CmsConnectionService> _logger;

    public CmsConnectionService(ICmsConnectionRepository connections, ICmsAuditRepository audit, IWebsiteRepository websites, CmsProviderRegistry providers,
        ISecretStore secrets, IEntitlementService entitlements, CmsOptions options, IClock clock, ILogger<CmsConnectionService> logger)
    {
        _connections = connections;
        _audit = audit;
        _websites = websites;
        _providers = providers;
        _secrets = secrets;
        _entitlements = entitlements;
        _options = options;
        _clock = clock;
        _logger = logger;
    }

    private static ValidationException Invalid(string field, string message) =>
        new(new Dictionary<string, string[]> { [field] = new[] { message } });

    private async Task EnsureEnabledAsync(Guid organizationId, CancellationToken ct)
    {
        if (!_options.Enabled) throw new ForbiddenException("CMS integration is disabled.");
        if (!await _entitlements.IsFeatureEnabledAsync(organizationId, FeatureCodes.OnPageCmsIntegration, ct))
        {
            throw new EntitlementException(FeatureCodes.OnPageCmsIntegration, 0, 0, "CMS integration is not included in your plan.");
        }
    }

    public async Task<IReadOnlyList<CmsProviderDto>> ListProvidersAsync(Guid organizationId, CancellationToken ct = default)
    {
        await EnsureEnabledAsync(organizationId, ct);
        return _providers.List();
    }

    public async Task<IReadOnlyList<CmsConnectionDto>> ListAsync(Guid organizationId, Guid websiteId, CancellationToken ct = default)
    {
        await EnsureEnabledAsync(organizationId, ct);
        _ = await _websites.GetAsync(organizationId, websiteId, ct) ?? throw new NotFoundException("Website", websiteId);
        return (await _connections.ListAsync(organizationId, websiteId, ct)).Select(ToDto).ToList();
    }

    public async Task<CmsConnectionDto> GetAsync(Guid organizationId, Guid websiteId, Guid connectionId, CancellationToken ct = default)
    {
        await EnsureEnabledAsync(organizationId, ct);
        return ToDto(await RequireAsync(organizationId, websiteId, connectionId, ct));
    }

    public async Task<CmsConnectionDto> CreateAsync(Guid organizationId, Guid userId, CreateCmsConnectionInput input, CancellationToken ct = default)
    {
        await EnsureEnabledAsync(organizationId, ct);
        var adapter = _providers.Resolve(input.Provider);
        var name = (input.Name ?? string.Empty).Trim();
        if (name.Length == 0 || name.Length > CmsRules.MaxNameLength) throw Invalid("name", $"Enter a connection name of up to {CmsRules.MaxNameLength} characters.");
        if (!CmsRules.TryNormalizeSiteIdentifier(input.SiteIdentifier, out var site)) throw Invalid("siteIdentifier", "Enter the CMS site address as an https URL.");
        if (!CmsRules.IsValidCredentialRef(input.CredentialRef)) throw Invalid("credentialRef", "The credential reference is invalid.");

        var website = await _websites.GetAsync(organizationId, input.WebsiteId, ct) ?? throw new NotFoundException("Website", input.WebsiteId);
        if (!CmsRules.SameHost(site, website.Url)) throw Invalid("siteIdentifier", "The CMS address must be on the website's domain.");
        if (await _secrets.GetSecretAsync(input.CredentialRef, ct) is null) throw Invalid("credentialRef", "The credential reference was not found in the secret store.");

        var now = _clock.UtcNow;
        var row = new CmsConnectionRow
        {
            Id = Guid.NewGuid(), OrganizationId = organizationId, WebsiteId = input.WebsiteId, Provider = adapter.Provider.ToString(), Name = name, SiteIdentifier = site,
            CredentialRef = input.CredentialRef, Status = nameof(CmsConnectionStatus.Pending), CreatedBy = userId, CreatedAt = now, UpdatedAt = now
        };
        if (!await _connections.TryInsertAsync(row, ct)) throw new ConflictException("A connection with this name already exists for the website.");

        await AuditAsync(row, userId, CmsAuditActions.ConnectionCreated, CmsAuditActions.ResultSuccess, null, ct);
        _logger.LogInformation("CMS connection {ConnectionId} created for website {WebsiteId} ({Provider})", row.Id, row.WebsiteId, row.Provider);
        return ToDto(row);
    }

    public async Task<CmsConnectionDto> UpdateAsync(Guid organizationId, Guid userId, Guid websiteId, UpdateCmsConnectionInput input, CancellationToken ct = default)
    {
        await EnsureEnabledAsync(organizationId, ct);
        var row = await RequireAsync(organizationId, websiteId, input.ConnectionId, ct);
        if (row.Status == nameof(CmsConnectionStatus.Disconnected)) throw new ConflictException("A disconnected connection cannot be changed.");

        var name = (input.Name ?? string.Empty).Trim();
        if (name.Length == 0 || name.Length > CmsRules.MaxNameLength) throw Invalid("name", $"Enter a connection name of up to {CmsRules.MaxNameLength} characters.");
        if (!CmsRules.TryNormalizeSiteIdentifier(input.SiteIdentifier, out var site)) throw Invalid("siteIdentifier", "Enter the CMS site address as an https URL.");
        var website = await _websites.GetAsync(organizationId, websiteId, ct) ?? throw new NotFoundException("Website", websiteId);
        if (!CmsRules.SameHost(site, website.Url)) throw Invalid("siteIdentifier", "The CMS address must be on the website's domain.");

        if (!await _connections.TryUpdateMetadataAsync(organizationId, row.Id, name, site, _clock.UtcNow, ct)) throw new ConflictException("A connection with this name already exists for the website.");

        await AuditAsync(row, userId, CmsAuditActions.ConnectionUpdated, CmsAuditActions.ResultSuccess, null, ct);
        return ToDto(await RequireAsync(organizationId, websiteId, row.Id, ct));
    }

    public async Task<CmsConnectionDto> TestAsync(Guid organizationId, Guid userId, Guid websiteId, Guid connectionId, CancellationToken ct = default)
    {
        await EnsureEnabledAsync(organizationId, ct);
        var row = await RequireAsync(organizationId, websiteId, connectionId, ct);
        if (row.Status is nameof(CmsConnectionStatus.Disconnected) or nameof(CmsConnectionStatus.Disabled)) throw new ConflictException("Enable the connection before testing it.");

        var adapter = _providers.Resolve(row.Provider);
        var secret = await _secrets.GetSecretAsync(row.CredentialRef, ct);
        var result = secret is null
            ? CmsOperationResult.Fail(CmsErrorKind.AuthenticationFailed, "The credential reference was not found in the secret store.")
            : await adapter.TestConnectionAsync(new CmsEndpoint(row.SiteIdentifier, secret), ct);

        var now = _clock.UtcNow;
        await _connections.SetTestResultAsync(organizationId, row.Id, result.Success ? nameof(CmsConnectionStatus.Connected) : nameof(CmsConnectionStatus.Failed), result.Summary, result.Success, now, ct);
        await AuditAsync(row, userId, CmsAuditActions.ConnectionTested, result.Success ? CmsAuditActions.ResultSuccess : CmsAuditActions.ResultFailed, result.Summary, ct);
        _logger.LogInformation("CMS connection {ConnectionId} tested: success {Success}, error {Error}", row.Id, result.Success, result.Error);
        return ToDto(await RequireAsync(organizationId, websiteId, row.Id, ct));
    }

    public async Task<CmsConnectionDto> SetEnabledAsync(Guid organizationId, Guid userId, Guid websiteId, Guid connectionId, bool enabled, CancellationToken ct = default)
    {
        await EnsureEnabledAsync(organizationId, ct);
        var row = await RequireAsync(organizationId, websiteId, connectionId, ct);
        if (row.Status == nameof(CmsConnectionStatus.Disconnected)) throw new ConflictException("A disconnected connection cannot be changed.");

        // Re-enabling needs a fresh test before anything can be published again.
        var target = enabled ? CmsConnectionStatus.Pending : CmsConnectionStatus.Disabled;
        await _connections.SetStatusAsync(organizationId, row.Id, target.ToString(), _clock.UtcNow, ct);
        await AuditAsync(row, userId, enabled ? CmsAuditActions.ConnectionEnabled : CmsAuditActions.ConnectionDisabled, CmsAuditActions.ResultSuccess, null, ct);
        return ToDto(await RequireAsync(organizationId, websiteId, row.Id, ct));
    }

    public async Task DisconnectAsync(Guid organizationId, Guid userId, Guid websiteId, Guid connectionId, CancellationToken ct = default)
    {
        await EnsureEnabledAsync(organizationId, ct);
        var row = await RequireAsync(organizationId, websiteId, connectionId, ct);
        if (row.Status == nameof(CmsConnectionStatus.Disconnected)) return;

        await _connections.SetStatusAsync(organizationId, row.Id, nameof(CmsConnectionStatus.Disconnected), _clock.UtcNow, ct);
        await AuditAsync(row, userId, CmsAuditActions.ConnectionDisconnected, CmsAuditActions.ResultSuccess, null, ct);
        _logger.LogInformation("CMS connection {ConnectionId} disconnected", row.Id);
    }

    private async Task<CmsConnectionRow> RequireAsync(Guid organizationId, Guid websiteId, Guid connectionId, CancellationToken ct)
    {
        var row = await _connections.GetAsync(organizationId, connectionId, ct);
        if (row is null || row.WebsiteId != websiteId) throw new NotFoundException("CmsConnection", connectionId);
        return row;
    }

    private Task AuditAsync(CmsConnectionRow row, Guid userId, string action, string result, string? response, CancellationToken ct) =>
        _audit.AddAsync(new NewCmsAudit(row.OrganizationId, row.WebsiteId, row.Id, null, null, action, null, null, userId, result, Truncate(response, 500), _clock.UtcNow), ct);

    private static string? Truncate(string? value, int max) => value is null || value.Length <= max ? value : value[..max];

    private static CmsConnectionDto ToDto(CmsConnectionRow r) =>
        new(r.Id, r.WebsiteId, r.Provider, r.Name, r.SiteIdentifier, r.Status, r.Status is not (nameof(CmsConnectionStatus.Disabled) or nameof(CmsConnectionStatus.Disconnected)),
            r.LastTestedAt, r.LastSuccessfulAt, r.LastTestMessage, r.CreatedBy, r.CreatedAt, r.UpdatedAt);
}

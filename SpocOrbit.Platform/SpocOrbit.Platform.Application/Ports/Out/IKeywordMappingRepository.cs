using SpocOrbit.Platform.Application.Models.Keywords;

namespace SpocOrbit.Platform.Application.Ports.Out;

/// <summary>
/// BE-ON-010: persistence for the shared keyword library and page keyword mappings. Every query filters <c>organization_id</c> and <c>website_id</c>.
/// A mapping change and its history row are written in ONE transaction, so a mapping never changes without its audit entry.
/// </summary>
public interface IKeywordMappingRepository
{
    /// <summary>Returns the id of the organization's keyword (case-insensitive), creating it only if it does not exist yet.</summary>
    Task<Guid> GetOrCreateKeywordAsync(Guid organizationId, string keywordText, DateTimeOffset now, CancellationToken ct = default);

    Task<KeywordMappingRow?> GetAsync(Guid organizationId, Guid websiteId, Guid mappingId, CancellationToken ct = default);

    /// <summary>The active primary mapping of a page (page URL compared case-insensitively), if any.</summary>
    Task<KeywordMappingRow?> GetActivePrimaryAsync(Guid organizationId, Guid websiteId, string pageUrl, CancellationToken ct = default);

    /// <summary>True when the page already has an active mapping of this keyword (optionally ignoring one mapping, for updates).</summary>
    Task<bool> ActiveMappingExistsAsync(Guid organizationId, Guid websiteId, string pageUrl, Guid keywordId, Guid? excludeMappingId,
        CancellationToken ct = default);

    /// <summary>Inserts the mapping and a "Created" history row atomically. A unique-index race is reported as <c>ConflictException</c>.</summary>
    Task AddAsync(KeywordMappingRow row, CancellationToken ct = default);

    /// <summary>Updates the mapping and writes a history row (action Updated/Archived) atomically. A unique-index race is reported as <c>ConflictException</c>.</summary>
    Task UpdateAsync(KeywordMappingRow row, string action, string? previousKeyword, string? previousMappingType, DateTimeOffset now,
        CancellationToken ct = default);

    /// <summary>Distinct pages (grouped case-insensitively by URL) matching the filter, deterministic order, plus the total before paging.</summary>
    Task<(IReadOnlyList<KeywordPageRow> Pages, long Total)> ListPagesAsync(Guid organizationId, Guid websiteId, KeywordMappingFilter filter,
        int offset, int take, CancellationToken ct = default);

    /// <summary>Mappings of the given pages (lower-cased URLs) honoring the same status filter as the page query.</summary>
    Task<IReadOnlyList<KeywordMappingRow>> ListByPagesAsync(Guid organizationId, Guid websiteId, IReadOnlyList<string> pageUrlsLower, string? status,
        CancellationToken ct = default);

    /// <summary>All active mappings of a website (analysis input), capped.</summary>
    Task<IReadOnlyList<KeywordMappingRow>> ListActiveAsync(Guid organizationId, Guid websiteId, int max, CancellationToken ct = default);

    Task<IReadOnlyList<KeywordSuggestionRow>> SearchKeywordsAsync(Guid organizationId, Guid websiteId, string term, int take, CancellationToken ct = default);

    /// <summary>Active-mapping counts (the same population as the default mapping list).</summary>
    Task<KeywordMappingCountsRow> GetCountsAsync(Guid organizationId, Guid websiteId, CancellationToken ct = default);

    /// <summary>GAP-14: active mappings across every website of the organization (the <c>onpage_keyword_mappings</c> live count).</summary>
    Task<long> CountActiveByOrganizationAsync(Guid organizationId, CancellationToken ct = default);

    /// <summary>Pages of the audit whose extraction completed (tenant, website and audit filtered through <c>crawl_jobs</c>).</summary>
    Task<int> CountAnalyzedPagesAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, CancellationToken ct = default);

    Task<(IReadOnlyList<KeywordMappingHistoryRow> Items, long Total)> ListHistoryAsync(Guid organizationId, Guid websiteId, string? pageUrl, int offset,
        int take, CancellationToken ct = default);
}

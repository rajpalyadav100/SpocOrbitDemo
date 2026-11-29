using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.Keywords;

namespace SpocOrbit.Platform.Application.Ports.In;

/// <summary>BE-ON-010.1/.2/.7: keyword mapping management for website pages. Tenant comes from the caller; the website must belong to the organization (404).</summary>
public interface IKeywordMappingService
{
    Task<KeywordPageMappingDto> CreateAsync(Guid organizationId, Guid userId, Guid websiteId, string pageUrl, string keyword, string mappingType,
        string? source, string? searchIntent, CancellationToken ct = default);

    /// <summary>Changes the keyword, role and/or intent of a mapping. Null arguments leave the field unchanged.</summary>
    Task<KeywordPageMappingDto> UpdateAsync(Guid organizationId, Guid userId, Guid websiteId, Guid mappingId, string? keyword, string? mappingType,
        string? searchIntent, CancellationToken ct = default);

    /// <summary>Archives the mapping (kept for history; never hard-deleted).</summary>
    Task ArchiveAsync(Guid organizationId, Guid userId, Guid websiteId, Guid mappingId, CancellationToken ct = default);

    Task<KeywordPageMappingDto> GetAsync(Guid organizationId, Guid websiteId, Guid mappingId, CancellationToken ct = default);

    Task<PagedResult<KeywordPageMappingDto>> ListAsync(Guid organizationId, Guid websiteId, KeywordMappingFilter filter, int page, int pageSize,
        CancellationToken ct = default);

    Task<IReadOnlyList<KeywordSuggestionDto>> SearchKeywordsAsync(Guid organizationId, Guid websiteId, string term, CancellationToken ct = default);

    Task<PagedResult<KeywordMappingHistoryDto>> ListHistoryAsync(Guid organizationId, Guid websiteId, string? pageUrl, int page, int pageSize,
        CancellationToken ct = default);

    /// <summary>Dashboard metrics. <paramref name="auditId"/> selects the audit run for "Pages Analyzed"; null uses the website's latest completed audit.</summary>
    Task<KeywordMappingSummaryDto> GetSummaryAsync(Guid organizationId, Guid websiteId, Guid? auditId, CancellationToken ct = default);
}

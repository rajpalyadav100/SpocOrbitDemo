using SpocOrbit.Platform.Application.Models.Keywords;

namespace SpocOrbit.Platform.Application.Ports.Out;

/// <summary>
/// BE-ON-010.2: the seam to an authorized keyword / rank-tracking provider. No provider integration exists in this repository, so the registered
/// implementation returns nothing and every metric is reported as unavailable. Implementations must never estimate or fabricate values, and must not
/// start rank-tracking jobs; they only read what an already-authorized source holds.
/// </summary>
public interface IKeywordMetricsProvider
{
    /// <summary>Metrics per keyword (case-insensitive key). Keywords without provider data are simply absent.</summary>
    Task<IReadOnlyDictionary<string, KeywordMetricsDto>> GetMetricsAsync(Guid organizationId, Guid websiteId, IReadOnlyCollection<string> keywords,
        CancellationToken ct = default);
}

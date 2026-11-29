using SpocOrbit.Platform.Application.Models.Keywords;
using SpocOrbit.Platform.Application.Ports.Out;

namespace SpocOrbit.Platform.Infrastructure.Repositories;

/// <summary>
/// BE-ON-010.2: default <see cref="IKeywordMetricsProvider"/>. No keyword-research or rank-tracking provider is integrated in this repository, so it returns
/// no data and every metric is reported as unavailable. It never estimates or fabricates values. Replace the DI registration when an authorized provider
/// exists (no change to services or API contracts is needed).
/// </summary>
public sealed class NullKeywordMetricsProvider : IKeywordMetricsProvider
{
    public Task<IReadOnlyDictionary<string, KeywordMetricsDto>> GetMetricsAsync(Guid organizationId, Guid websiteId, IReadOnlyCollection<string> keywords,
        CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyDictionary<string, KeywordMetricsDto>>(new Dictionary<string, KeywordMetricsDto>(StringComparer.OrdinalIgnoreCase));
}

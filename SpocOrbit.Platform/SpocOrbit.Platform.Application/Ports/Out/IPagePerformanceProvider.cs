using SpocOrbit.Platform.Domain.Enum;

namespace SpocOrbit.Platform.Application.Ports.Out;

/// <summary>DG-ON-012: why a provider call produced no measurement. <see cref="None"/> means a response was parsed (it may still be partial).</summary>
public enum PerformanceProviderFailure { None, Disabled, RateLimited, Timeout, Unavailable, InvalidUrl }

/// <summary>One metric returned by the provider. <see cref="ProviderRating"/> is the provider's own category (e.g. FAST, AVERAGE, SLOW), if any. Only metrics the provider
/// actually returned are listed; a missing metric is absent, never 0.</summary>
public sealed record ProviderMetric(string Code, decimal Value, string Unit, string? ProviderRating);

/// <summary>A provider diagnostic (Lighthouse audit) used as evidence. Savings are the provider's estimate, not a promise.</summary>
public sealed record ProviderDiagnostic(string AuditId, string Title, string? DisplayValue, decimal? Score, decimal? SavingsMs, decimal? SavingsBytes);

/// <summary>Result of measuring one URL on one device. Lab metrics (Lighthouse) and Field metrics (CrUX) are separate lists and are never merged.
/// <see cref="FieldIsOrigin"/> is true when the page had no CrUX data of its own and the field metrics are the whole origin's (site-wide) data; they are then stored under
/// a separate source (<see cref="PerformanceSources.Origin"/>) and never raise page issues.</summary>
public sealed record PagePerformanceResult(
    PerformanceProviderFailure Failure,
    string Provider,
    string? ProviderVersion,
    DateTimeOffset MeasuredAt,
    string? TestConditions,
    decimal? Score,
    IReadOnlyList<ProviderMetric> LabMetrics,
    IReadOnlyList<ProviderMetric> FieldMetrics,
    IReadOnlyList<ProviderDiagnostic> Diagnostics,
    bool FieldIsOrigin = false)
{
    public static PagePerformanceResult Failed(PerformanceProviderFailure failure, string provider, DateTimeOffset now) =>
        new(failure, provider, null, now, null, null, Array.Empty<ProviderMetric>(), Array.Empty<ProviderMetric>(), Array.Empty<ProviderDiagnostic>());
}

/// <summary>
/// DG-ON-012: single outbound seam to the performance measurement provider (Google PageSpeed Insights: Lighthouse lab data plus CrUX field data in one response).
/// The implementation never throws to the host: every failure is returned as a <see cref="PerformanceProviderFailure"/>, secrets are never logged and the page URL is
/// validated against <c>SsrfGuard</c> before it is sent.
/// </summary>
/// <summary>DG-ON-012: source labels of stored measurements.</summary>
public static class PerformanceSources
{
    /// <summary>Source of origin-level (site-wide) CrUX field rows: "{provider} (origin)", so they are never mixed or compared with page-level rows of the same provider.</summary>
    public static string Origin(string provider) => $"{provider} (origin)";
}

public interface IPagePerformanceProvider
{
    string Name { get; }

    /// <summary>False when no credentials/endpoint are configured; audits are then refused instead of fabricating results.</summary>
    bool IsConfigured { get; }

    Task<PagePerformanceResult> MeasureAsync(string url, PerformanceDevice device, CancellationToken ct = default);
}

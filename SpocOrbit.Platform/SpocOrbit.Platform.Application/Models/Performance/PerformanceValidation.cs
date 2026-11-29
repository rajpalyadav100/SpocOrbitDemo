using SpocOrbit.Platform.Application.Models.Performance;
using SpocOrbit.Platform.Application.Seo.Performance;

namespace SpocOrbit.Platform.Application.Models.Performance;

/// <summary>DG-ON-012: allow-lists shared by the request validators and the service, so a filter or sort value is checked in one place. Pure.</summary>
public static class PerformanceValidation
{
    /// <summary>Devices a new audit can measure (providers measure Mobile and Desktop only).</summary>
    public static readonly IReadOnlyList<string> AuditDevices = new[] { "Mobile", "Desktop" };
    /// <summary>Devices stored data can be filtered by.</summary>
    public static readonly IReadOnlyList<string> Devices = new[] { "Mobile", "Desktop", "Tablet", "Unknown" };
    public static readonly IReadOnlyList<string> MeasurementTypes = new[] { "Lab", "Field" };
    public static readonly IReadOnlyList<string> Ratings = new[] { "Good", "NeedsImprovement", "Poor" };
    public static readonly IReadOnlyList<string> Sources = new[] { "PageSpeed Insights" };
    public static readonly IReadOnlyList<string> PageSortFields = new[] { "score", "measuredAt" };
    public static readonly IReadOnlyList<string> SortDirections = new[] { "asc", "ascending", "desc", "descending" };
    public static readonly IReadOnlyList<string> Priorities = new[] { "Low", "Medium", "High" };
    public static readonly IReadOnlyList<string> RecommendationStatuses = new[] { "Pending", "InReview", "Approved", "Dismissed", "Completed" };
    public static readonly IReadOnlyList<string> RecommendationSources = new[] { "Rule", "Ai" };
    public static readonly IReadOnlyList<string> Categories = new[]
    {
        PerformanceRuleCatalog.LcpCategory, PerformanceRuleCatalog.InpCategory, PerformanceRuleCatalog.ClsCategory, PerformanceRuleCatalog.OtherCategory
    };

    public static bool IsEmptyOrOneOf(string? value, IReadOnlyList<string> allowed) =>
        string.IsNullOrWhiteSpace(value) || allowed.Any(a => a.Equals(value.Trim(), StringComparison.OrdinalIgnoreCase));

    /// <summary>"All" (or empty) means no filter.</summary>
    public static bool IsAllOrOneOf(string? value, IReadOnlyList<string> allowed) =>
        string.IsNullOrWhiteSpace(value) || value.Trim().Equals("All", StringComparison.OrdinalIgnoreCase) || allowed.Any(a => a.Equals(value.Trim(), StringComparison.OrdinalIgnoreCase));

    public static bool IsMetric(string? value) =>
        string.IsNullOrWhiteSpace(value) || value.Trim().Equals("All", StringComparison.OrdinalIgnoreCase) || PerformanceMetricCodes.All.Any(m => m.Equals(value.Trim(), StringComparison.OrdinalIgnoreCase));

    public static bool IsDescending(string? direction) => direction is not null && direction.StartsWith("desc", StringComparison.OrdinalIgnoreCase);

    /// <summary>Canonical spelling of an allow-listed value (null for empty or "All").</summary>
    public static string? Canonical(string? value, IReadOnlyList<string> allowed)
    {
        if (string.IsNullOrWhiteSpace(value) || value.Trim().Equals("All", StringComparison.OrdinalIgnoreCase)) return null;
        return allowed.FirstOrDefault(a => a.Equals(value.Trim(), StringComparison.OrdinalIgnoreCase));
    }

    public static string? CanonicalMetric(string? value) => Canonical(value, PerformanceMetricCodes.All);
}

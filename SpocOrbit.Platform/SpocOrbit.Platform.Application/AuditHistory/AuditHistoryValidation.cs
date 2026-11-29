using SpocOrbit.Platform.Application.Models.AuditHistory;

namespace SpocOrbit.Platform.Application.AuditHistory;

/// <summary>DG-ON-013: shared validator predicates (allow-lists keep unknown filter/sort values away from SQL).</summary>
public static class AuditHistoryValidation
{
    public const int MaxSearchLength = 200;
    public const int MaxRangeDays = 366;

    /// <summary>Empty, "All" or one of the allowed values (case-insensitive).</summary>
    public static bool IsAllOrOneOf(string? value, IEnumerable<string> allowed) =>
        string.IsNullOrWhiteSpace(value) || value.Equals("All", StringComparison.OrdinalIgnoreCase)
        || allowed.Contains(value, StringComparer.OrdinalIgnoreCase);

    public static bool IsEmptyOrOneOf(string? value, IEnumerable<string> allowed) =>
        string.IsNullOrWhiteSpace(value) || allowed.Contains(value, StringComparer.Ordinal);

    public static bool IsSortDirection(string? value) =>
        string.IsNullOrWhiteSpace(value) || value.Equals("asc", StringComparison.OrdinalIgnoreCase) || value.Equals("desc", StringComparison.OrdinalIgnoreCase);

    public static bool IsValidRange(DateTimeOffset? from, DateTimeOffset? to) =>
        from is null || to is null || (from < to && (to.Value - from.Value).TotalDays <= MaxRangeDays);
}

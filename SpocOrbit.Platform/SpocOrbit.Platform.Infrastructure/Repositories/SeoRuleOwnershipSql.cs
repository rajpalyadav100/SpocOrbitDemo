using SpocOrbit.Platform.Application.Seo;

namespace SpocOrbit.Platform.Infrastructure.Repositories;

/// <summary>GAP-05: SQL predicate that keeps superseded (duplicate) SEO rule codes out of the current findings set, so a check is
/// counted once by its owner. Built from the code-defined <see cref="SeoRuleOwnership"/> constants only (no user input).
/// Existing rows are not modified, so history and lookups by id still see them.</summary>
internal static class SeoRuleOwnershipSql
{
    private static readonly string CodeList =
        string.Join(", ", SeoRuleOwnership.SupersededCodes.Select(c => $"N'{c.Replace("'", "''")}'"));

    /// <summary><c>&lt;column&gt; NOT IN (N'SEO_TITLE_MISSING', N'TECH-001', ...)</c></summary>
    public static string NotSuperseded(string column) => $"{column} NOT IN ({CodeList})";
}

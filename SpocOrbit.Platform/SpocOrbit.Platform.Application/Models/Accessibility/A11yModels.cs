using System.Text.Json;
using System.Text.Json.Serialization;

namespace SpocOrbit.Platform.Application.Models.Accessibility;

// ---- Raw axe-core JSON (the output of axe.run() in the browser) ----

/// <summary>Shape of axe.run() output. We only act on violations (automated pass/fail) and
/// incomplete (axe couldn't determine automatically → flagged for manual review).</summary>
public sealed class AxeRunResult
{
    public List<AxeRule> Violations { get; set; } = new();
    public List<AxeRule> Incomplete { get; set; } = new();
    /// <summary>axe-core engine info reported by axe.run() (name/version).</summary>
    public AxeTestEngine? TestEngine { get; set; }
}

public sealed class AxeRule
{
    public string Id { get; set; } = string.Empty;
    /// <summary>"minor" | "moderate" | "serious" | "critical", or absent for incomplete results.</summary>
    public string? Impact { get; set; }
    public string Description { get; set; } = string.Empty;
    public string Help { get; set; } = string.Empty;
    public string? HelpUrl { get; set; }
    public List<string> Tags { get; set; } = new();
    public List<AxeNode> Nodes { get; set; } = new();
}

public sealed class AxeTestEngine
{
    public string? Name { get; set; }
    public string? Version { get; set; }
}

public sealed class AxeNode
{
    public string? Html { get; set; }
    /// <summary>Per-node impact (axe reports one per node); the finding uses the highest.</summary>
    public string? Impact { get; set; }
    public string? FailureSummary { get; set; }
    /// <summary>Raw JSON: usually string[] of CSS selectors, but nested arrays appear for elements
    /// inside iframes — kept as JsonElement and flattened by <see cref="AccessibilitySelectors"/>.</summary>
    public JsonElement Target { get; set; }
}

public static class AccessibilitySelectors
{
    /// <summary>Flattens axe's target (string[] normally, nested arrays for iframe-nested elements)
    /// into a single readable selector string.</summary>
    public static string Flatten(JsonElement target)
    {
        var parts = new List<string>();
        Collect(target, parts);
        return string.Join(" ", parts);
    }

    private static void Collect(JsonElement el, List<string> into)
    {
        switch (el.ValueKind)
        {
            case JsonValueKind.String:
                var s = el.GetString();
                if (!string.IsNullOrWhiteSpace(s)) into.Add(s);
                break;
            case JsonValueKind.Array:
                foreach (var child in el.EnumerateArray()) Collect(child, into);
                break;
        }
    }
}

// ---- Persistence row (Dapper) ----

public sealed class A11yFindingRow
{
    public Guid Id { get; set; }
    public string AxeRuleId { get; set; } = string.Empty;
    public string PlatformRuleCode { get; set; } = string.Empty;
    public int? Impact { get; set; }
    public int Severity { get; set; }
    public string Url { get; set; } = string.Empty;
    public string? Selector { get; set; }
    public string? Evidence { get; set; }
    public string Description { get; set; } = string.Empty;
    public string? HelpUrl { get; set; }
    public bool NeedsManualReview { get; set; }
    public int Status { get; set; }
    public DateTimeOffset FirstSeenAt { get; set; }
    public DateTimeOffset LastSeenAt { get; set; }
    // BE-A11Y-001
    public string ReviewType { get; set; } = "Automated";
    public int? ElementCount { get; set; }
    public Guid? CrawlJobId { get; set; }
    /// <summary>JSON array of tags, e.g. ["wcag:1.1.1","level:A"].</summary>
    public string Tags { get; set; } = "[]";
    /// <summary>Structured evidence (schemaVersion 1) — detail only.</summary>
    public string? EvidenceJson { get; set; }
}

// ---- API DTOs ----

public sealed record A11yFindingDto(
    Guid Id,
    string AxeRuleId,
    string PlatformRuleCode,
    string? Impact,
    string Severity,
    string Url,
    string? Selector,
    string? Evidence,
    string Description,
    string? HelpUrl,
    bool NeedsManualReview,
    string Status,
    DateTimeOffset FirstSeenAt,
    DateTimeOffset LastSeenAt,
    string ReviewType = "Automated",
    int ElementCount = 1);

public sealed record A11yFindingSummary(int Total, int Errors, int Warnings, int Infos, int NeedsManualReview);

/// <summary>List response. <c>Page</c>/<c>PageSize</c>/<c>TotalCount</c> are BE-A11Y-001 additions; the
/// pre-existing <c>Summary</c>/<c>Findings</c> shape is unchanged so current clients keep working.</summary>
public sealed record A11yFindingsResponse(A11yFindingSummary Summary, IReadOnlyList<A11yFindingDto> Findings,
    int Page = 1, int PageSize = 25, long TotalCount = 0);

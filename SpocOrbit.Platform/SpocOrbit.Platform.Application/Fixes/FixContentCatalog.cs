using System.Reflection;
using System.Text.Json;

namespace SpocOrbit.Platform.Application.Fixes;

/// <summary>Reviewed fix guidance (impact, steps, references) embedded in the assembly — never edited at runtime.
/// Entries are keyed by template key; templates that serve many rules (structure/generic) also have one entry per
/// rule code, which takes precedence.</summary>
public static class FixContentCatalog
{
    private const string ResourcePrefix = "SpocOrbit.Platform.Application.Fixes.Content.";
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    /// <summary>Neutral content for a rule whose entry is missing (a coverage test makes sure that never happens for known rules).</summary>
    public static readonly FixContentEntry Fallback = new(
        "This problem can stop some people from using this part of your site.",
        new[] { "Open the affected element.", "Follow the linked guidance for this rule.", "Ask a person to check the result." },
        Array.Empty<ReferenceDto>());

    private static readonly Lazy<IReadOnlyDictionary<string, FixContentEntry>> Entries = new(Load);

    public static IReadOnlyDictionary<string, FixContentEntry> All => Entries.Value;

    /// <summary>Content for a rule (rule-specific entry first, then the template's own).</summary>
    public static FixContentEntry? Get(string templateKey, string ruleCode) =>
        All.TryGetValue(ruleCode, out var byRule) ? byRule
        : All.TryGetValue(templateKey, out var byTemplate) ? byTemplate
        : null;

    private static IReadOnlyDictionary<string, FixContentEntry> Load()
    {
        var assembly = typeof(FixContentCatalog).Assembly;
        var all = new Dictionary<string, FixContentEntry>(StringComparer.Ordinal);

        foreach (var name in assembly.GetManifestResourceNames()
                     .Where(n => n.StartsWith(ResourcePrefix, StringComparison.Ordinal) && n.EndsWith(".json", StringComparison.Ordinal))
                     .OrderBy(n => n, StringComparer.Ordinal))
        {
            using var stream = assembly.GetManifestResourceStream(name)!;
            var file = JsonSerializer.Deserialize<Dictionary<string, FixContentFileEntry>>(stream, Json)
                ?? new Dictionary<string, FixContentFileEntry>();

            foreach (var (key, entry) in file)
            {
                all[key] = new FixContentEntry(entry.Impact, entry.Steps,
                    entry.References.Select(r => new ReferenceDto(r.Title, r.Url)).ToList());
            }
        }

        // DG-GAP-04: per-rule On-Page content derived from the module catalogs; a reviewed JSON entry for the same code wins.
        foreach (var (code, entry) in OnPageFixContent.Entries()) all.TryAdd(code, entry);

        return all;
    }

    private sealed class FixContentFileEntry
    {
        public string Impact { get; set; } = string.Empty;
        public List<string> Steps { get; set; } = new();
        public List<FixContentFileReference> References { get; set; } = new();
    }

    private sealed class FixContentFileReference
    {
        public string Title { get; set; } = string.Empty;
        public string Url { get; set; } = string.Empty;
    }
}

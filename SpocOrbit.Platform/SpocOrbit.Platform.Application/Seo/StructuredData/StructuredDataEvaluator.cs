using System.Globalization;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using SpocOrbit.Platform.Domain.Enum;

namespace SpocOrbit.Platform.Application.Seo.StructuredData;

/// <summary>BE-ON-009: one versioned rule definition (SD-001..SD-010). Rule codes are persisted in <c>seo_findings</c>; do not renumber.</summary>
public sealed record StructuredDataRuleDef(string Code, string Name, SeoSeverity Severity, string Description, string Recommendation);

/// <summary>BE-ON-009: code-defined rule catalog. The version is stored as <c>rule_version</c> on findings; bump it when a rule's meaning changes.
/// Missing structured data on a page stays with the existing SEO_STRUCTURED_DATA_MISSING rule, so no SD rule duplicates it.</summary>
public static class StructuredDataRuleCatalog
{
    public const string Version = "1.0.0";

    public static readonly IReadOnlyList<StructuredDataRuleDef> Definitions = new[]
    {
        new StructuredDataRuleDef("SD-001", "Invalid JSON-LD Syntax", SeoSeverity.Error, "A JSON-LD block cannot be parsed as JSON.", "Fix the JSON syntax (quotes, commas, brackets) of the JSON-LD block."),
        new StructuredDataRuleDef("SD-002", "Missing Required Property", SeoSeverity.Warning, "A property required by the schema definition is missing.", "Add the required property with a valid value, then revalidate."),
        new StructuredDataRuleDef("SD-003", "Invalid Property Value", SeoSeverity.Error, "A structured-data property has an invalid value, type or structure.", "Correct the value so it matches the type schema.org expects for the property."),
        new StructuredDataRuleDef("SD-004", "Unsupported Schema Type", SeoSeverity.Info, "The detected type or vocabulary is not covered by the maintained definitions, so it was not validated.", "No action is required unless the type should be validated; confirm the type is a valid schema.org type."),
        new StructuredDataRuleDef("SD-005", "Multiple Conflicting Entities", SeoSeverity.Warning, "The same entity is described more than once with different content on a page.", "Keep one consistent definition per entity (same @id must describe the same data)."),
        new StructuredDataRuleDef("SD-006", "Malformed Microdata", SeoSeverity.Error, "Microdata markup is incomplete or inconsistent (for example an itemscope without itemtype).", "Add the missing itemtype or move the itemprop inside an itemscope."),
        new StructuredDataRuleDef("SD-007", "Missing Recommended Property", SeoSeverity.Warning, "A recommended property is missing.", "Consider adding the recommended property to give more complete structured data."),
        new StructuredDataRuleDef("SD-008", "Rich Result Eligibility Information", SeoSeverity.Info, "Informational result of checking documented rich-result requirements. It is not a guarantee that a rich result will be shown.", "Review the listed requirements. Meeting them does not guarantee a rich result."),
        new StructuredDataRuleDef("SD-009", "Duplicate Structured Data", SeoSeverity.Warning, "The same structured-data entity appears more than once on a page.", "Remove the duplicate block so each entity is declared once."),
        new StructuredDataRuleDef("SD-010", "Invalid Date Format", SeoSeverity.Error, "A date property is not in ISO 8601 format.", "Use ISO 8601, e.g. 2026-11-12 or 2026-11-12T09:20:00+00:00.")
    };

    public static StructuredDataRuleDef? Find(string code) => Definitions.FirstOrDefault(d => d.Code == code);
}

/// <summary>
/// BE-ON-009: pure validation engine. Takes the parser's entity and the maintained definitions and returns validation status, informational rich-result
/// eligibility, property-level results and findings. Parsing status is never changed here and validation never implies rich-result display.
/// </summary>
public static class StructuredDataEvaluator
{
    private const int MaxNestedDepth = 4;
    private const int MaxFindingsPerEntity = 50;
    private static readonly Regex IsoDate = new(@"^\d{4}-\d{2}-\d{2}([T ]\d{2}:\d{2}(:\d{2}(\.\d+)?)?(Z|[+-]\d{2}:?\d{2})?)?$", RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(100));

    public static EntityEvaluation Evaluate(ParsedEntity e)
    {
        var findings = new List<EntityFinding>();
        var props = new List<PropertyResult>();
        var type = e.SchemaType ?? "Unknown";

        // Parser problems become findings (they never change the parsing status itself).
        foreach (var issue in e.Issues)
        {
            var code = issue.Code switch
            {
                ParseIssueCodes.InvalidSyntax => "SD-001",
                ParseIssueCodes.MalformedMicrodata => "SD-006",
                ParseIssueCodes.UnsupportedVocabulary => "SD-004",
                _ => "SD-003"
            };
            Add(findings, code, type, issue.Property, issue.Message, issue.Snippet);
        }

        if (e.Data is null || e.Parsing == StructuredDataParsingStatus.Failed)
        {
            return Finish(e, StructuredDataValidationStatus.NotValidated, StructuredDataRichResult.NotEvaluated, props, findings, null);
        }

        var def = e.SchemaType is null ? null : SchemaDefinitionCatalog.Find(e.SchemaType);
        if (def is null)
        {
            if (e.SchemaType is not null)
                Add(findings, "SD-004", type, "@type", $"Schema type '{e.OriginalType}' is not covered by the maintained definitions; its properties were not validated.", null);
            var richUnknown = e.SchemaType is null ? StructuredDataRichResult.NotEvaluated : StructuredDataRichResult.Unknown;
            return Finish(e, StructuredDataValidationStatus.NotValidated, richUnknown, props, findings, null);
        }

        ValidateObject(e.Data, def, string.Empty, 0, type, props, findings);

        // Rich-result eligibility: only for types whose documented requirements are modeled; informational, never a guarantee.
        var rich = StructuredDataRichResult.NotEvaluated;
        if (def.RichResultMissing is not null)
        {
            var missing = def.RichResultMissing(e.Data);
            rich = missing.Count == 0 ? StructuredDataRichResult.Eligible : StructuredDataRichResult.NotEligible;
            var message = missing.Count == 0
                ? $"Documented {def.RichResultName} requirements are met. This is informational and does not guarantee a rich result."
                : $"Documented {def.RichResultName} requirements not met: {string.Join(", ", missing)}. This is informational.";
            Add(findings, "SD-008", type, null, message, null);
        }

        var hasError = findings.Any(f => Severity(f.RuleCode) == SeoSeverity.Error);
        var hasWarning = findings.Any(f => Severity(f.RuleCode) == SeoSeverity.Warning);
        var validation = hasError ? StructuredDataValidationStatus.Invalid : hasWarning ? StructuredDataValidationStatus.Warning : StructuredDataValidationStatus.Valid;
        return Finish(e, validation, rich, props, findings, def);
    }

    /// <summary>Page-level findings: SD-009 for identical repeated entities, SD-005 for the same @id described with different content.</summary>
    public static IReadOnlyList<(string EntityKey, EntityFinding Finding)> EvaluatePage(IReadOnlyList<ParsedEntity> entities)
    {
        var result = new List<(string, EntityFinding)>();
        var usable = entities.Where(x => x.Data is not null).ToList();

        foreach (var group in usable.GroupBy(x => x.ContentHash).Where(g => g.Count() > 1))
        {
            foreach (var dup in group.Skip(1))
                result.Add((dup.EntityKey, Make("SD-009", dup.SchemaType ?? "Unknown", null,
                    $"The {dup.SchemaType ?? "structured data"} entity appears {group.Count()} times on this page.", null)));
        }

        foreach (var group in usable.Where(x => x.EntityId is not null).GroupBy(x => x.EntityId!).Where(g => g.Select(x => x.ContentHash).Distinct().Count() > 1))
        {
            foreach (var conflicting in group.Skip(1).Where(x => x.ContentHash != group.First().ContentHash))
                result.Add((conflicting.EntityKey, Make("SD-005", conflicting.SchemaType ?? "Unknown", "@id",
                    $"The @id '{group.Key}' is defined more than once with different content.", null)));
        }
        return result;
    }

    public static EntityFinding Make(string code, string type, string? property, string message, string? evidence) =>
        new(code, type, property, message, evidence is null ? null : Trim(evidence, 300), StructuredDataRuleCatalog.Find(code)!.Recommendation);

    private static SeoSeverity Severity(string code) => StructuredDataRuleCatalog.Find(code)?.Severity ?? SeoSeverity.Info;

    private static EntityEvaluation Finish(ParsedEntity e, StructuredDataValidationStatus validation, StructuredDataRichResult rich, List<PropertyResult> props,
        List<EntityFinding> findings, SchemaDefinition? _)
    {
        var errors = findings.Where(f => Severity(f.RuleCode) == SeoSeverity.Error).Select(f => Describe(f)).ToList();
        var warnings = findings.Where(f => Severity(f.RuleCode) == SeoSeverity.Warning).Select(f => Describe(f)).ToList();
        if (validation == StructuredDataValidationStatus.NotValidated) { errors = errors.Take(MaxFindingsPerEntity).ToList(); }
        return new EntityEvaluation(validation, rich, props, findings.Take(MaxFindingsPerEntity).ToList(), errors, warnings);
    }

    private static string Describe(EntityFinding f) => $"{f.RuleCode}: {f.Message}";

    private static void Add(List<EntityFinding> list, string code, string type, string? property, string message, string? evidence)
    {
        if (list.Count < MaxFindingsPerEntity) list.Add(Make(code, type, property, message, evidence));
    }

    private static void ValidateObject(JsonObject obj, SchemaDefinition def, string path, int depth, string rootType, List<PropertyResult> props, List<EntityFinding> findings)
    {
        string P(string name) => path.Length == 0 ? name : $"{path}.{name}";

        foreach (var required in def.Required)
        {
            if (SchemaDefinitionCatalog.Has(obj, required)) continue;
            props.Add(new PropertyResult(P(required), null, "Missing", "Required property is missing.", "SD-002"));
            Add(findings, "SD-002", rootType, P(required), $"Required property '{P(required)}' is missing for {def.Type}.", null);
        }
        foreach (var recommended in def.Recommended)
        {
            if (SchemaDefinitionCatalog.Has(obj, recommended) || def.Required.Contains(recommended)) continue;
            props.Add(new PropertyResult(P(recommended), null, "Missing", "Recommended property is missing.", "SD-007"));
            Add(findings, "SD-007", rootType, P(recommended), $"Recommended property '{P(recommended)}' is missing for {def.Type}.", null);
        }

        foreach (var (name, value) in obj)
        {
            if (name.StartsWith('@') || value is null) continue;
            if (!def.Properties.TryGetValue(name, out var pd))
            {
                props.Add(new PropertyResult(P(name), Display(value), "Unrecognized", "Property is not in the maintained definition; it was not validated.", null));
                continue;
            }

            var error = CheckValue(pd, value, out var isDate);
            if (error is not null)
            {
                props.Add(new PropertyResult(P(name), Display(value), "Invalid", error, isDate ? "SD-010" : "SD-003"));
                Add(findings, isDate ? "SD-010" : "SD-003", rootType, P(name), $"'{P(name)}': {error}", Display(value));
                continue;
            }

            props.Add(new PropertyResult(P(name), Display(value), "Valid", "Accepted", null));
            if (depth < MaxNestedDepth) ValidateNested(pd, value, P(name), depth, rootType, props, findings);
        }
    }

    private static void ValidateNested(PropertyDef pd, JsonNode value, string path, int depth, string rootType, List<PropertyResult> props, List<EntityFinding> findings)
    {
        var objects = value switch { JsonObject o => new List<JsonObject> { o }, JsonArray a => a.OfType<JsonObject>().Take(20).ToList(), _ => new List<JsonObject>() };
        foreach (var nested in objects)
        {
            var nestedType = SchemaTypeNormalizer.TypesOf(nested["@type"]).Select(SchemaTypeNormalizer.Normalize).FirstOrDefault(t => t is not null);
            if (nestedType is null) continue;
            if (pd.Types is { Length: > 0 } allowed && !allowed.Contains(nestedType, StringComparer.Ordinal) && SchemaDefinitionCatalog.Find(nestedType) is { } actual
                && !allowed.Any(a => SchemaDefinitionCatalog.Find(a)?.Type == actual.Type))
            {
                props.Add(new PropertyResult(path, nestedType, "Invalid", $"Type '{nestedType}' is not expected here (expected {string.Join(", ", allowed)}).", "SD-003"));
                Add(findings, "SD-003", rootType, path, $"'{path}' has unexpected type '{nestedType}' (expected {string.Join(", ", allowed)}).", null);
                continue;
            }
            if (SchemaDefinitionCatalog.Find(nestedType) is { } nestedDef)
                ValidateObject(nested, nestedDef, path, depth + 1, rootType, props, findings);
        }
    }

    /// <summary>Returns an error message, or null when the value matches the expected kind. <paramref name="isDate"/> routes the finding to SD-010.</summary>
    private static string? CheckValue(PropertyDef pd, JsonNode value, out bool isDate)
    {
        isDate = false;
        var items = value is JsonArray a ? a.ToList() : new List<JsonNode?> { value };
        if (items.Count == 0) return "Value is empty.";
        foreach (var item in items)
        {
            var error = CheckOne(pd, item, out var date);
            if (error is not null) { isDate = date; return error; }
        }
        return null;
    }

    private static string? CheckOne(PropertyDef pd, JsonNode? item, out bool isDate)
    {
        isDate = false;
        var text = item is JsonValue v && v.TryGetValue<string>(out var s) ? s : null;
        switch (pd.Kind)
        {
            case PropKind.Text:
                return item is JsonValue && (text is null || !string.IsNullOrWhiteSpace(text)) ? null : "Expected a text value.";
            case PropKind.Url:
                return text is not null && Uri.TryCreate(text.Trim(), UriKind.Absolute, out var u) && (u.Scheme == Uri.UriSchemeHttp || u.Scheme == Uri.UriSchemeHttps) ? null : "Expected an absolute http(s) URL.";
            case PropKind.Number:
                if (item is JsonValue nv && (nv.TryGetValue<double>(out _) || nv.TryGetValue<long>(out _))) return null;
                return text is not null && double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out _) ? null : "Expected a number.";
            case PropKind.Date:
                isDate = true;
                return text is not null && IsoDate.IsMatch(text.Trim()) && DateTimeOffset.TryParse(text.Trim(), CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out _)
                    ? null : "Expected an ISO 8601 date (e.g. 2026-11-12 or 2026-11-12T09:20:00+00:00).";
            case PropKind.Object:
                return item is JsonObject ? null : "Expected a nested object.";
            case PropKind.TextOrObject:
                return item is JsonObject || (item is JsonValue && (text is null || !string.IsNullOrWhiteSpace(text))) ? null : "Expected text or a nested object.";
            case PropKind.Image:
                if (item is JsonObject io) return SchemaDefinitionCatalog.Has(io, "url") || SchemaDefinitionCatalog.Has(io, "contentUrl") ? null : "Image object needs a url.";
                return text is not null && (Uri.TryCreate(text.Trim(), UriKind.Absolute, out _) || text.StartsWith('/')) ? null : "Expected an image URL or ImageObject.";
            case PropKind.Enum:
                var member = text is null ? null : text.Contains('/') ? text[(text.LastIndexOf('/') + 1)..] : text;
                return member is not null && pd.Values!.Contains(member, StringComparer.Ordinal) ? null : $"Expected one of: {string.Join(", ", pd.Values!)}.";
            default:
                return null;
        }
    }

    private static string? Display(JsonNode? n) => n is null ? null : Trim(n.ToJsonString().Trim('"'), 200);

    private static string Trim(string s, int max) => s.Length > max ? s[..max] : s;
}

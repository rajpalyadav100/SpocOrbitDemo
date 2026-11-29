using System.Diagnostics;
using System.Text.Json.Nodes;
using SpocOrbit.Platform.Application.Configuration;
using SpocOrbit.Platform.Domain.Enum;

namespace SpocOrbit.Platform.Application.Seo.StructuredData;

/// <summary>
/// BE-ON-009: JSON-LD parser. Works on the JSON-LD node already captured by page-facts extraction (the page is never re-downloaded and nothing is executed).
/// Flattens arrays and <c>@graph</c>, checks <c>@context</c> / <c>@type</c> / structure, enforces the configured limits (payload, depth, property count, time)
/// and returns one <see cref="ParsedEntity"/> per entity, or one failed entity per unreadable block. Never throws: a bad block never affects other blocks or pages.
/// </summary>
public static class JsonLdParser
{
    public static IReadOnlyList<ParsedEntity> Parse(JsonNode block, int blockIndex, StructuredDataOptions options)
    {
        var raw = block is JsonObject bo && bo["raw"] is JsonValue rv && rv.TryGetValue<string>(out var rs) ? rs : null;

        if (block is not JsonObject obj || !(obj["valid"] is JsonValue v && v.TryGetValue<bool>(out var ok) && ok))
        {
            return new[]
            {
                Failed(blockIndex, 0, StructuredDataParsingStatus.Invalid, ParseIssueCodes.InvalidSyntax, "The JSON-LD block is not valid JSON.", raw)
            };
        }

        if (obj["truncated"] is JsonValue tv && tv.TryGetValue<bool>(out var truncated) && truncated)
        {
            return new[]
            {
                Failed(blockIndex, 0, StructuredDataParsingStatus.Failed, ParseIssueCodes.Oversized,
                    $"The JSON-LD payload is larger than the {options.MaxPayloadChars} character limit and was not parsed.", null)
            };
        }

        if (obj["data"] is null)
        {
            return new[] { Failed(blockIndex, 0, StructuredDataParsingStatus.Failed, ParseIssueCodes.InvalidStructure, "The JSON-LD block has no readable content.", null) };
        }

        var sw = Stopwatch.StartNew();
        var items = new List<(JsonNode Node, JsonNode? Context)>();
        Flatten(obj["data"], null, 0, items);

        var result = new List<ParsedEntity>();
        for (var i = 0; i < items.Count; i++)
        {
            if (sw.ElapsedMilliseconds > options.ParseTimeoutMs)
            {
                result.Add(Failed(blockIndex, i, StructuredDataParsingStatus.Failed, ParseIssueCodes.Timeout, "Parsing exceeded the time limit; remaining entities of this block were skipped.", null));
                break;
            }

            var (node, context) = items[i];
            result.Add(node is JsonObject entity
                ? ParseEntity(entity, context, blockIndex, i, options)
                : Failed(blockIndex, i, StructuredDataParsingStatus.Invalid, ParseIssueCodes.InvalidStructure,
                    "A JSON-LD item is not an object (unexpected data type).", Snippet(node.ToJsonString())));
        }
        return result;
    }

    private static void Flatten(JsonNode? node, JsonNode? context, int level, List<(JsonNode, JsonNode?)> items)
    {
        if (node is null || level > 4) return;
        switch (node)
        {
            case JsonArray array:
                foreach (var element in array) Flatten(element, context, level + 1, items);
                break;
            case JsonObject o:
                var ctx = o["@context"] ?? context;
                if (o["@graph"] is JsonArray graph) foreach (var element in graph) Flatten(element, ctx, level + 1, items);
                else items.Add((o, ctx));
                break;
            default:
                items.Add((node, context));
                break;
        }
    }

    private static ParsedEntity ParseEntity(JsonObject entity, JsonNode? context, int block, int index, StructuredDataOptions options)
    {
        var raw = entity.ToJsonString();
        var issues = new List<ParseIssue>();
        var status = StructuredDataParsingStatus.Valid;
        void Add(StructuredDataParsingStatus s, string code, string message, string? property = null)
        {
            issues.Add(new ParseIssue(code, message, property, property is null ? Snippet(raw) : Snippet(entity[property]?.ToJsonString() ?? raw)));
            if (s > status) status = s;
        }

        var depth = Depth(entity, 0);
        var properties = CountProperties(entity, 0);
        if (depth > options.MaxDepth)
            Add(StructuredDataParsingStatus.Failed, ParseIssueCodes.TooDeep, $"The entity is nested deeper than the limit of {options.MaxDepth} levels.");
        else if (properties > options.MaxProperties)
            Add(StructuredDataParsingStatus.Failed, ParseIssueCodes.TooManyProperties, $"The entity has more than {options.MaxProperties} properties.");

        string? original = null, schemaType = null;
        var support = StructuredDataTypeSupport.Unknown;
        if (status != StructuredDataParsingStatus.Failed)
        {
            CheckContext(context, Add);

            var types = SchemaTypeNormalizer.TypesOf(entity["@type"]);
            if (entity["@type"] is null) Add(StructuredDataParsingStatus.Invalid, ParseIssueCodes.MissingType, "The entity has no @type.", "@type");
            else if (types.Count == 0) Add(StructuredDataParsingStatus.Invalid, ParseIssueCodes.InvalidType, "@type must be a non-empty string or an array of strings.", "@type");
            else
            {
                original = string.Join(", ", types);
                var normalized = types.Select(SchemaTypeNormalizer.Normalize).ToList();
                schemaType = normalized.FirstOrDefault(t => t is not null && SchemaTypeNormalizer.Classify(t) == StructuredDataTypeSupport.Supported)
                             ?? normalized.FirstOrDefault(t => t is not null);
                support = SchemaTypeNormalizer.Classify(schemaType);
                if (schemaType is null && status < StructuredDataParsingStatus.Unsupported)
                    Add(StructuredDataParsingStatus.Unsupported, ParseIssueCodes.UnsupportedVocabulary, "The @type is not a schema.org type.", "@type");
            }
        }

        JsonObject? data = null;
        if (status != StructuredDataParsingStatus.Failed)
        {
            data = SchemaTypeNormalizer.NormalizeTree(entity);
        }

        var name = Str(entity, "name") ?? Str(entity, "headline");
        var hash = SdHash.Hex(data?.ToJsonString() ?? raw);
        return new ParsedEntity(StructuredDataFormats.JsonLd, SdHash.EntityKey(StructuredDataFormats.JsonLd, block, index, raw), original, schemaType, support,
            Str(entity, "@id"), name, data, status == StructuredDataParsingStatus.Failed ? null : raw, status, issues, hash);
    }

    private static void CheckContext(JsonNode? context, Action<StructuredDataParsingStatus, string, string, string?> add)
    {
        switch (context)
        {
            case null:
                add(StructuredDataParsingStatus.Invalid, ParseIssueCodes.MissingContext, "The entity has no @context (expected https://schema.org).", "@context");
                break;
            case JsonValue v when v.TryGetValue<string>(out var s):
                if (string.IsNullOrWhiteSpace(s)) add(StructuredDataParsingStatus.Invalid, ParseIssueCodes.InvalidContext, "@context is empty.", "@context");
                else if (!s.Contains("schema.org", StringComparison.OrdinalIgnoreCase))
                    add(StructuredDataParsingStatus.Unsupported, ParseIssueCodes.UnsupportedVocabulary, "@context is not the schema.org vocabulary.", "@context");
                break;
            case JsonArray a:
                if (a.Any(e => e is not (JsonValue or JsonObject))) add(StructuredDataParsingStatus.Invalid, ParseIssueCodes.InvalidContext, "@context contains an unexpected value.", "@context");
                else if (!a.Any(e => e?.ToJsonString().Contains("schema.org", StringComparison.OrdinalIgnoreCase) == true))
                    add(StructuredDataParsingStatus.Unsupported, ParseIssueCodes.UnsupportedVocabulary, "@context is not the schema.org vocabulary.", "@context");
                break;
            case JsonObject o:
                if (!o.ToJsonString().Contains("schema.org", StringComparison.OrdinalIgnoreCase))
                    add(StructuredDataParsingStatus.Unsupported, ParseIssueCodes.UnsupportedVocabulary, "@context does not reference the schema.org vocabulary.", "@context");
                break;
            default:
                add(StructuredDataParsingStatus.Invalid, ParseIssueCodes.InvalidContext, "@context must be a string, object or array.", "@context");
                break;
        }
    }

    private static int Depth(JsonNode? node, int level) => level > 64 ? level : node switch
    {
        JsonObject o => o.Count == 0 ? level + 1 : o.Max(kv => Depth(kv.Value, level + 1)),
        JsonArray a => a.Count == 0 ? level : a.Max(e => Depth(e, level)),
        _ => level
    };

    private static int CountProperties(JsonNode? node, int level) => level > 64 ? 0 : node switch
    {
        JsonObject o => o.Count + o.Sum(kv => CountProperties(kv.Value, level + 1)),
        JsonArray a => a.Sum(e => CountProperties(e, level + 1)),
        _ => 0
    };

    private static ParsedEntity Failed(int block, int index, StructuredDataParsingStatus status, string code, string message, string? raw) =>
        new(StructuredDataFormats.JsonLd, SdHash.EntityKey(StructuredDataFormats.JsonLd, block, index, $"{code}|{raw}"), null, null, StructuredDataTypeSupport.Unknown, null, null,
            null, raw, status, new[] { new ParseIssue(code, message, null, Snippet(raw)) }, SdHash.Hex($"{code}|{raw}"));

    private static string? Str(JsonObject o, string key) => o[key] is JsonValue v && v.TryGetValue<string>(out var s) && !string.IsNullOrWhiteSpace(s) ? s.Trim() : null;

    private static string? Snippet(string? s) => s is null ? null : s.Length > 300 ? s[..300] : s;
}

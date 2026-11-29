using System.Text.Json.Nodes;
using SpocOrbit.Platform.Application.Configuration;
using SpocOrbit.Platform.Domain.Enum;

namespace SpocOrbit.Platform.Application.Seo.StructuredData;

/// <summary>
/// BE-ON-009: Microdata parser. The HTML scan (itemscope / itemtype / itemprop / nesting) already happened during page-facts extraction
/// (<see cref="Extraction.MicrodataExtractor"/>); this converts that item tree into entities, identifies the type from <c>itemtype</c>, and distinguishes
/// unsupported markup (a non schema.org itemtype) from invalid markup (itemscope without itemtype, itemprop outside an itemscope, depth/size limits).
/// </summary>
public static class MicrodataParser
{
    private const string NoItemtypeMarker = "no itemtype";

    public static IReadOnlyList<ParsedEntity> Parse(JsonNode block, int blockIndex, StructuredDataOptions options)
    {
        var result = new List<ParsedEntity>();
        if (block is not JsonObject obj) return result;

        if (obj["truncated"] is JsonValue tv && tv.TryGetValue<bool>(out var truncated) && truncated)
        {
            result.Add(Block(blockIndex, 0, StructuredDataParsingStatus.Failed, ParseIssueCodes.Oversized,
                $"The Microdata payload is larger than the {options.MaxPayloadChars} character limit and was not parsed."));
            return result;
        }

        // Block-level markup problems (the missing-itemtype case is reported on the item itself).
        var blockIssues = obj["issues"] is JsonArray ia
            ? ia.OfType<JsonValue>().Select(i => i.TryGetValue<string>(out var s) ? s : null).Where(s => s is not null && !s.Contains(NoItemtypeMarker)).Select(s => s!).ToList()
            : new List<string>();
        if (blockIssues.Count > 0)
        {
            result.Add(Block(blockIndex, 0, StructuredDataParsingStatus.Invalid, ParseIssueCodes.MalformedMicrodata, string.Join(" ", blockIssues)));
        }

        if (obj["data"] is JsonArray items)
        {
            for (var i = 0; i < items.Count; i++)
            {
                if (items[i] is JsonObject item) result.Add(ParseItem(item, blockIndex, i + 1, options));
            }
        }
        return result;
    }

    private static ParsedEntity ParseItem(JsonObject item, int block, int index, StructuredDataOptions options)
    {
        var raw = item.ToJsonString();
        var issues = new List<ParseIssue>();
        var status = StructuredDataParsingStatus.Valid;

        var types = SchemaTypeNormalizer.TypesOf(item["@type"]);
        string? schemaType = null, original = null;
        var support = StructuredDataTypeSupport.Unknown;
        if (types.Count == 0)
        {
            status = StructuredDataParsingStatus.Invalid;
            issues.Add(new ParseIssue(ParseIssueCodes.MalformedMicrodata, "An itemscope has no itemtype, so its schema type cannot be identified.", "itemtype", Snippet(raw)));
        }
        else
        {
            original = string.Join(", ", types);
            var normalized = types.Select(SchemaTypeNormalizer.Normalize).ToList();
            schemaType = normalized.FirstOrDefault(t => t is not null && SchemaTypeNormalizer.Classify(t) == StructuredDataTypeSupport.Supported)
                         ?? normalized.FirstOrDefault(t => t is not null);
            support = SchemaTypeNormalizer.Classify(schemaType);
            if (schemaType is null)
            {
                status = StructuredDataParsingStatus.Unsupported;
                issues.Add(new ParseIssue(ParseIssueCodes.UnsupportedVocabulary, "The itemtype is not a schema.org type.", "itemtype", Snippet(raw)));
            }
        }

        var properties = Count(item, 0);
        if (properties > options.MaxProperties)
        {
            status = StructuredDataParsingStatus.Failed;
            issues.Add(new ParseIssue(ParseIssueCodes.TooManyProperties, $"The item has more than {options.MaxProperties} properties.", null, Snippet(raw)));
        }

        var data = status == StructuredDataParsingStatus.Failed ? null : SchemaTypeNormalizer.NormalizeTree(item);
        var name = item["name"] is JsonValue v && v.TryGetValue<string>(out var n) && !string.IsNullOrWhiteSpace(n) ? n.Trim() : null;
        var id = item["@id"] is JsonValue iv && iv.TryGetValue<string>(out var s) && !string.IsNullOrWhiteSpace(s) ? s.Trim() : null;
        return new ParsedEntity(StructuredDataFormats.Microdata, SdHash.EntityKey(StructuredDataFormats.Microdata, block, index, raw), original, schemaType, support, id, name,
            data, status == StructuredDataParsingStatus.Failed ? null : raw, status, issues, SdHash.Hex(data?.ToJsonString() ?? raw));
    }

    private static int Count(JsonNode? node, int level) => level > 64 ? 0 : node switch
    {
        JsonObject o => o.Count + o.Sum(kv => Count(kv.Value, level + 1)),
        JsonArray a => a.Sum(e => Count(e, level + 1)),
        _ => 0
    };

    private static ParsedEntity Block(int block, int index, StructuredDataParsingStatus status, string code, string message) =>
        new(StructuredDataFormats.Microdata, SdHash.EntityKey(StructuredDataFormats.Microdata, block, index, $"{code}|{message}"), null, null, StructuredDataTypeSupport.Unknown,
            null, null, null, null, status, new[] { new ParseIssue(code, message) }, SdHash.Hex($"{code}|{message}"));

    private static string? Snippet(string? s) => s is null ? null : s.Length > 300 ? s[..300] : s;
}

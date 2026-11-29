using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using SpocOrbit.Platform.Domain.Enum;

namespace SpocOrbit.Platform.Application.Seo.StructuredData;

/// <summary>
/// BE-ON-009: normalizes schema type names (<c>https://schema.org/Product</c>, <c>schema:Product</c>, <c>Product</c> -> <c>Product</c>) and classifies them against the
/// maintained definitions. Supported = defined in <see cref="SchemaDefinitionCatalog"/>; Unsupported = a well-formed schema.org name without a definition;
/// Unknown = cannot be identified (foreign vocabulary or malformed). The original value is always preserved by the caller.
/// </summary>
public static class SchemaTypeNormalizer
{
    private static readonly Regex Identifier = new("^[A-Za-z][A-Za-z0-9]*$", RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(100));

    /// <summary>Returns the bare type name, or null when it is not a schema.org type (foreign vocabulary, empty or malformed).</summary>
    public static string? Normalize(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return null;
        var t = raw.Trim();

        if (t.Contains("://", StringComparison.Ordinal))
        {
            if (!Uri.TryCreate(t, UriKind.Absolute, out var uri)) return null;
            var host = uri.Host.ToLowerInvariant();
            if (host != "schema.org" && host != "www.schema.org") return null;
            t = (uri.Fragment.Length > 1 ? uri.Fragment[1..] : uri.AbsolutePath).Trim('/');
            var slash = t.LastIndexOf('/');
            if (slash >= 0) t = t[(slash + 1)..];
        }
        else if (t.StartsWith("schema:", StringComparison.OrdinalIgnoreCase))
        {
            t = t[7..];
        }

        return Identifier.IsMatch(t) ? t : null;
    }

    public static StructuredDataTypeSupport Classify(string? normalized)
    {
        if (normalized is null) return StructuredDataTypeSupport.Unknown;
        return SchemaDefinitionCatalog.Find(normalized) is not null ? StructuredDataTypeSupport.Supported : StructuredDataTypeSupport.Unsupported;
    }

    /// <summary>Deep copy with every <c>@type</c> normalized and <c>@context</c> removed (NormalizedData). Depth is bounded by the parser's limit.</summary>
    public static JsonObject NormalizeTree(JsonObject source)
    {
        var copy = new JsonObject();
        foreach (var (key, value) in source)
        {
            if (key == "@context") continue;
            copy[key] = key == "@type" ? NormalizeTypeNode(value) : NormalizeNode(value);
        }
        return copy;
    }

    private static JsonNode? NormalizeNode(JsonNode? node) => node switch
    {
        JsonObject o => NormalizeTree(o),
        JsonArray a => new JsonArray(a.Select(NormalizeNode).ToArray()),
        null => null,
        _ => node.DeepClone()
    };

    private static JsonNode? NormalizeTypeNode(JsonNode? node) => node switch
    {
        JsonValue v when v.TryGetValue<string>(out var s) => JsonValue.Create(Normalize(s) ?? s),
        JsonArray a => new JsonArray(a.Select(NormalizeTypeNode).ToArray()),
        null => null,
        _ => node.DeepClone()
    };

    /// <summary>All type strings of a node's <c>@type</c> (string or array of strings).</summary>
    public static IReadOnlyList<string> TypesOf(JsonNode? typeNode)
    {
        switch (typeNode)
        {
            case JsonValue v when v.TryGetValue<string>(out var s) && !string.IsNullOrWhiteSpace(s):
                return new[] { s.Trim() };
            case JsonArray a:
                return a.OfType<JsonValue>().Select(i => i.TryGetValue<string>(out var x) ? x : null)
                    .Where(x => !string.IsNullOrWhiteSpace(x)).Select(x => x!.Trim()).ToList();
            default:
                return Array.Empty<string>();
        }
    }
}

using System.Text;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace SpocOrbit.Platform.Application.Extraction;

/// <summary>
/// BE-ON-009: bounded, pure Microdata scanner used during page-facts extraction (the HTML is already in memory, nothing is re-downloaded).
/// It walks the tags with a stack and builds a JSON item tree (<c>itemscope</c>, <c>itemtype</c>, <c>itemprop</c>, <c>itemid</c>, nested items) without
/// executing or evaluating anything. Malformed markup (itemprop outside an itemscope, itemscope without itemtype, items nested too deeply or too many)
/// is reported in <c>issues</c> and never throws. Returns null when the page has no Microdata at all.
/// </summary>
public static partial class MicrodataExtractor
{
    private const int MaxItems = 200;
    private const int MaxDepth = 10;
    private const int MaxValueChars = 1_000;
    private const int MaxIssues = 10;

    private static readonly HashSet<string> VoidTags = new(StringComparer.OrdinalIgnoreCase)
    {
        "meta", "link", "img", "br", "hr", "input", "source", "area", "base", "col", "embed", "param", "track", "wbr"
    };

    private sealed class Frame
    {
        public string Tag = string.Empty;
        public JsonObject? Item;          // set when the element has itemscope
        public string[] Props = Array.Empty<string>();
        public StringBuilder? Text;       // collects text for a property without itemscope
        public string? ValueAttr;         // resolved value from attributes (content/src/href/...)
    }

    /// <summary>Builds the structured-data node for the page or null when no itemscope/itemprop exists. A scan that exceeds the regex time limit becomes an
    /// invalid node (never an exception), so one hostile page cannot fail the page-facts extraction.</summary>
    public static JsonNode? Extract(string html, int maxPayloadChars)
    {
        try
        {
            return ExtractCore(html, maxPayloadChars);
        }
        catch (RegexMatchTimeoutException)
        {
            const string message = "Microdata could not be scanned within the time limit.";
            return new JsonObject
            {
                ["format"] = "microdata", ["valid"] = false, ["types"] = new JsonArray(), ["error"] = message, ["issues"] = new JsonArray((JsonNode)JsonValue.Create(message)!)
            };
        }
    }

    private static JsonNode? ExtractCore(string html, int maxPayloadChars)
    {
        if (string.IsNullOrEmpty(html) || html.IndexOf("itemscope", StringComparison.OrdinalIgnoreCase) < 0 && html.IndexOf("itemprop", StringComparison.OrdinalIgnoreCase) < 0)
        {
            return null;
        }

        var issues = new List<string>();
        var roots = new JsonArray();
        var stack = new List<Frame>();
        var itemCount = 0;
        var cleaned = ScriptOrStyle().Replace(html, " ");

        var pos = 0;
        foreach (Match m in TagRegex().Matches(cleaned))
        {
            if (m.Index > pos) AppendText(stack, cleaned.AsSpan(pos, m.Index - pos));
            pos = m.Index + m.Length;

            var closing = m.Groups[1].Value == "/";
            var tag = m.Groups[2].Value.ToLowerInvariant();
            if (closing)
            {
                Close(stack, tag);
                continue;
            }

            var attrs = ParseAttrs(m.Groups[3].Value);
            var selfClosed = m.Groups[4].Value == "/" || VoidTags.Contains(tag);
            attrs.TryGetValue("itemprop", out var itemprop);
            var props = string.IsNullOrWhiteSpace(itemprop) ? Array.Empty<string>() : itemprop.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            var hasScope = attrs.ContainsKey("itemscope");

            JsonObject? item = null;
            if (hasScope)
            {
                var depth = stack.Count(f => f.Item is not null);
                if (itemCount >= MaxItems) AddIssue(issues, $"More than {MaxItems} Microdata items; the rest were skipped.");
                else if (depth >= MaxDepth) AddIssue(issues, $"Microdata items nested deeper than {MaxDepth} levels were skipped.");
                else
                {
                    itemCount++;
                    item = new JsonObject();
                    if (attrs.TryGetValue("itemtype", out var itemtype) && !string.IsNullOrWhiteSpace(itemtype))
                    {
                        var types = itemtype.Split(' ', StringSplitOptions.RemoveEmptyEntries);
                        item["@type"] = types.Length == 1 ? JsonValue.Create(types[0]) : new JsonArray(types.Select(t => (JsonNode)JsonValue.Create(t)!).ToArray());
                    }
                    else
                    {
                        AddIssue(issues, "An itemscope has no itemtype, so its schema type cannot be identified.");
                    }
                    if (attrs.TryGetValue("itemid", out var itemId) && !string.IsNullOrWhiteSpace(itemId)) item["@id"] = itemId.Trim();

                    var parent = NearestItem(stack);
                    if (props.Length > 0 && parent is not null)
                    {
                        foreach (var p in props) AddValue(parent, p, item);
                    }
                    else if (props.Length > 0)
                    {
                        AddIssue(issues, "An itemprop with an itemscope appears outside any parent item.");
                        roots.Add(item);
                    }
                    else
                    {
                        roots.Add(item);
                    }
                }
            }
            else if (props.Length > 0 && NearestItem(stack) is null)
            {
                AddIssue(issues, "An itemprop appears outside any itemscope.");
            }

            var frame = new Frame { Tag = tag, Item = item, Props = props };
            if (!hasScope && props.Length > 0)
            {
                frame.ValueAttr = AttrValue(tag, attrs);
                if (frame.ValueAttr is null && !selfClosed) frame.Text = new StringBuilder();
            }

            if (selfClosed)
            {
                Commit(stack, frame);
            }
            else
            {
                stack.Add(frame);
            }
        }

        while (stack.Count > 0) Close(stack, stack[^1].Tag);

        if (roots.Count == 0 && issues.Count == 0) return null;

        var typeSet = new SortedSet<string>(StringComparer.Ordinal);
        CollectTypes(roots, typeSet);
        var node = new JsonObject
        {
            ["format"] = "microdata",
            ["valid"] = issues.Count == 0,
            ["types"] = new JsonArray(typeSet.Select(t => (JsonNode)JsonValue.Create(t)!).ToArray())
        };
        if (issues.Count > 0)
        {
            node["error"] = issues[0];
            node["issues"] = new JsonArray(issues.Select(i => (JsonNode)JsonValue.Create(i)!).ToArray());
        }
        if (roots.ToJsonString().Length <= maxPayloadChars) node["data"] = roots;
        else node["truncated"] = true;
        return node;
    }

    private static void AddIssue(List<string> issues, string message)
    {
        if (issues.Count < MaxIssues && !issues.Contains(message)) issues.Add(message);
    }

    private static JsonObject? NearestItem(List<Frame> stack)
    {
        for (var i = stack.Count - 1; i >= 0; i--)
        {
            if (stack[i].Item is not null) return stack[i].Item;
        }
        return null;
    }

    private static void AppendText(List<Frame> stack, ReadOnlySpan<char> text)
    {
        if (stack.Count == 0) return;
        var decoded = System.Net.WebUtility.HtmlDecode(text.ToString());
        foreach (var f in stack)
        {
            if (f.Text is { } sb && sb.Length < MaxValueChars) sb.Append(decoded);
        }
    }

    /// <summary>Pops frames up to and including the matching open tag (tolerates unclosed children); an unmatched closing tag is ignored.</summary>
    private static void Close(List<Frame> stack, string tag)
    {
        var index = stack.FindLastIndex(f => f.Tag == tag);
        if (index < 0) return;
        for (var i = stack.Count - 1; i >= index; i--)
        {
            var frame = stack[i];
            stack.RemoveAt(i);
            Commit(stack, frame);
        }
    }

    /// <summary>Writes a finished property element's value into its parent item. Items were attached when opened.</summary>
    private static void Commit(List<Frame> stack, Frame frame)
    {
        if (frame.Props.Length == 0 || frame.Item is not null) return;
        var parent = NearestItem(stack);
        if (parent is null) return;
        var value = frame.ValueAttr ?? Normalize(frame.Text?.ToString());
        if (value is null) return;
        foreach (var p in frame.Props) AddValue(parent, p, value is null ? null : JsonValue.Create(Truncate(value)));
    }

    private static void AddValue(JsonObject target, string name, JsonNode? value)
    {
        if (!target.TryGetPropertyValue(name, out var existing) || existing is null)
        {
            target[name] = value;
        }
        else if (existing is JsonArray arr)
        {
            arr.Add(value);
        }
        else
        {
            target[name] = new JsonArray(existing.DeepClone(), value);
        }
    }

    private static string? AttrValue(string tag, Dictionary<string, string> a)
    {
        string? Get(string n) => a.TryGetValue(n, out var v) ? v : null;
        return tag switch
        {
            "meta" => Get("content"),
            "img" or "audio" or "video" or "source" or "embed" or "iframe" or "track" => Get("src"),
            "a" or "area" or "link" => Get("href"),
            "object" => Get("data"),
            "time" => Get("datetime"),
            "data" or "meter" => Get("value"),
            _ => null
        };
    }

    private static string? Normalize(string? s)
    {
        if (string.IsNullOrWhiteSpace(s)) return null;
        var t = Whitespace().Replace(s, " ").Trim();
        return t.Length == 0 ? null : t;
    }

    private static string Truncate(string s) => s.Length > MaxValueChars ? s[..MaxValueChars] : s;

    private static Dictionary<string, string> ParseAttrs(string raw)
    {
        var d = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (Match m in AttrRegex().Matches(raw))
        {
            var name = m.Groups[1].Value;
            var value = m.Groups[2].Success ? m.Groups[2].Value : m.Groups[3].Success ? m.Groups[3].Value : m.Groups[4].Success ? m.Groups[4].Value : string.Empty;
            d.TryAdd(name, System.Net.WebUtility.HtmlDecode(value).Trim());
        }
        return d;
    }

    private static void CollectTypes(JsonNode? node, ISet<string> types)
    {
        switch (node)
        {
            case JsonObject o:
                foreach (var (k, v) in o)
                {
                    if (k == "@type")
                    {
                        if (v is JsonValue jv && jv.TryGetValue<string>(out var s)) types.Add(s);
                        else if (v is JsonArray arr)
                            foreach (var i in arr) if (i is JsonValue iv && iv.TryGetValue<string>(out var s2)) types.Add(s2);
                    }
                    else CollectTypes(v, types);
                }
                break;
            case JsonArray a:
                foreach (var i in a) CollectTypes(i, types);
                break;
        }
    }

    [GeneratedRegex("<(script|style|noscript)\\b[^>]*>.*?</\\1>", RegexOptions.IgnoreCase | RegexOptions.Singleline, 2000)]
    private static partial Regex ScriptOrStyle();

    [GeneratedRegex("<(/?)([a-zA-Z][a-zA-Z0-9:-]*)((?:\\s+(?:\"[^\"]*\"|'[^']*'|[^\\s>\"'])+)*)\\s*(/?)>", RegexOptions.Singleline, 2000)]
    private static partial Regex TagRegex();

    [GeneratedRegex("([a-zA-Z_:][-a-zA-Z0-9_:.]*)(?:\\s*=\\s*(?:\"([^\"]*)\"|'([^']*)'|([^\\s\"'>]+)))?", RegexOptions.Singleline)]
    private static partial Regex AttrRegex();

    [GeneratedRegex("\\s+")]
    private static partial Regex Whitespace();
}

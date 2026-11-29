using System.Net;
using System.Text;
using System.Text.RegularExpressions;

namespace SpocOrbit.Platform.Application.Fixes;

/// <summary>
/// Minimal, allowlisted editor for a single HTML element's start tag (BE-FIX-001). Templates never string-join
/// evidence into markup: the start tag is parsed into attributes, exactly one attribute is changed, and the tag is
/// serialized again with every value HTML-encoded. Everything after the start tag is the customer's own markup and
/// is copied unchanged (callers run <see cref="ContentSafetyGuard.IsUnsafeHtml"/> on the snippet first).
/// Returns null when the snippet isn't a parseable element, so the caller emits no code for it.
/// </summary>
public static class HtmlSnippetEditor
{
    private static readonly Regex StartTag = new(
        @"^\s*<(?<tag>[a-zA-Z][a-zA-Z0-9:-]*)(?<attrs>(?:\s+[^\s=>/""']+(?:\s*=\s*(?:""[^""]*""|'[^']*'|[^\s""'>]+))?)*)\s*(?<self>/?)>",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    private static readonly Regex Attribute = new(
        @"\s+(?<name>[^\s=>/""']+)(?:\s*=\s*(?:""(?<dq>[^""]*)""|'(?<sq>[^']*)'|(?<bare>[^\s""'>]+)))?",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    private sealed record Parsed(string Tag, List<(string Name, string? Value)> Attributes, bool SelfClosing, string Rest);

    private static Parsed? Parse(string html)
    {
        var m = StartTag.Match(html);
        if (!m.Success) return null;

        var attrs = new List<(string, string?)>();
        foreach (Match a in Attribute.Matches(m.Groups["attrs"].Value))
        {
            string? value = null;
            if (a.Groups["dq"].Success) value = a.Groups["dq"].Value;
            else if (a.Groups["sq"].Success) value = a.Groups["sq"].Value;
            else if (a.Groups["bare"].Success) value = a.Groups["bare"].Value;
            attrs.Add((a.Groups["name"].Value, value is null ? null : WebUtility.HtmlDecode(value)));
        }

        return new Parsed(m.Groups["tag"].Value, attrs, m.Groups["self"].Value == "/", html[m.Length..]);
    }

    private static string Serialize(Parsed p)
    {
        var sb = new StringBuilder("<").Append(p.Tag);
        foreach (var (name, value) in p.Attributes)
        {
            sb.Append(' ').Append(name);
            if (value is not null) sb.Append("=\"").Append(WebUtility.HtmlEncode(value)).Append('"');
        }

        if (p.SelfClosing) sb.Append(" /");
        return sb.Append('>').Append(p.Rest).ToString();
    }

    /// <summary>The element's tag name (lower-case), or null if the snippet doesn't start with an element.</summary>
    public static string? TagName(string html) => Parse(html)?.Tag.ToLowerInvariant();

    public static string? GetAttribute(string html, string name)
    {
        var p = Parse(html);
        return p?.Attributes.FirstOrDefault(a => a.Name.Equals(name, StringComparison.OrdinalIgnoreCase)).Value;
    }

    /// <summary>Sets (or adds) one attribute. The value is encoded when serialized; callers validate its content.</summary>
    public static string? SetAttribute(string html, string name, string value)
    {
        var p = Parse(html);
        if (p is null) return null;

        var index = p.Attributes.FindIndex(a => a.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
        if (index >= 0) p.Attributes[index] = (p.Attributes[index].Name, value);
        else p.Attributes.Add((name, value));
        return Serialize(p);
    }

    public static string? RemoveAttribute(string html, string name)
    {
        var p = Parse(html);
        if (p is null) return null;

        p.Attributes.RemoveAll(a => a.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
        return Serialize(p);
    }
}

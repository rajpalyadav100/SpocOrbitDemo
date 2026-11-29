using System.Net;
using System.Text;
using System.Text.RegularExpressions;

namespace SpocOrbit.Platform.Application.Fixes;

/// <summary>BE-FIX-001 content safety. Evidence comes from customer pages and is untrusted, while generated code is
/// copied by developers into their codebase — so nothing the page supplied may be smuggled into a suggestion.</summary>
public static class ContentSafetyGuard
{
    public const int MaxBeforeChars = 500;

    private static readonly Regex DangerousTags = new(@"<\s*(script|iframe|object|embed)\b", RegexOptions.IgnoreCase | RegexOptions.Compiled | RegexOptions.CultureInvariant);
    private static readonly Regex EventHandler = new(@"[\s""'/]on[a-z]+\s*=", RegexOptions.IgnoreCase | RegexOptions.Compiled | RegexOptions.CultureInvariant);
    private static readonly Regex ScriptUrl = new(@"(javascript|vbscript)\s*:|data\s*:\s*text/html", RegexOptions.IgnoreCase | RegexOptions.Compiled | RegexOptions.CultureInvariant);
    private static readonly Regex CssExpression = new(@"expression\s*\(|url\s*\(\s*['""]?\s*javascript", RegexOptions.IgnoreCase | RegexOptions.Compiled | RegexOptions.CultureInvariant);
    private static readonly Regex Lang = new(@"^[a-zA-Z]{2,3}(-[a-zA-Z0-9]{2,8})*$", RegexOptions.Compiled | RegexOptions.CultureInvariant);
    private static readonly Regex HexColor = new(@"^#[0-9a-fA-F]{6}$", RegexOptions.Compiled | RegexOptions.CultureInvariant);
    private static readonly Regex PlaceholderSyntax = new(@"^\[[^<>""'`\r\n]{1,120}\]$", RegexOptions.Compiled | RegexOptions.CultureInvariant);
    private static readonly Regex SafeSelector = new(@"^[A-Za-z0-9_\-#.\s>+~:\[\]=""'()*,|^$]{1,300}$", RegexOptions.Compiled | RegexOptions.CultureInvariant);

    /// <summary>True when the snippet contains something that must never be reproduced: script-capable tags,
    /// inline event handlers, script URLs, CSS expressions or Unicode bidi controls ("Trojan Source").
    /// <paramref name="allowedRootTag"/> lets a template that targets e.g. an iframe accept its own element.</summary>
    public static bool IsUnsafeHtml(string html, string? allowedRootTag = null)
    {
        if (HasBidiControl(html)) return true;

        var checkedHtml = html;
        if (allowedRootTag is not null)
        {
            var root = new Regex($@"^\s*<\s*{Regex.Escape(allowedRootTag)}\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
            checkedHtml = root.Replace(html, "<x", 1);
        }

        return DangerousTags.IsMatch(checkedHtml) || EventHandler.IsMatch(checkedHtml)
            || ScriptUrl.IsMatch(checkedHtml) || CssExpression.IsMatch(checkedHtml);
    }

    public static bool HasBidiControl(string text) =>
        text.Any(c => (c >= '\u202A' && c <= '\u202E') || (c >= '\u2066' && c <= '\u2069'));

    /// <summary>Removes control characters (keeping newline and tab).</summary>
    public static string StripControl(string text)
    {
        var sb = new StringBuilder(text.Length);
        foreach (var c in text)
        {
            if (!char.IsControl(c) || c == '\n' || c == '\t') sb.Append(c);
        }

        return sb.ToString();
    }

    /// <summary>The customer's own snippet, shown as text: control characters stripped, truncated with an ellipsis.</summary>
    public static string PrepareBefore(string html, out bool truncated)
    {
        var clean = StripControl(html).Trim();
        truncated = clean.Length > MaxBeforeChars;
        return truncated ? clean[..(MaxBeforeChars - 1)] + "…" : clean;
    }

    public static string EncodeAttribute(string value) => WebUtility.HtmlEncode(value);

    public static bool IsValidLang(string value) => Lang.IsMatch(value);
    public static bool IsValidHexColor(string value) => HexColor.IsMatch(value);
    public static bool IsValidPlaceholder(string token) => PlaceholderSyntax.IsMatch(token);
    public static bool IsSafeCssSelector(string selector) =>
        SafeSelector.IsMatch(selector) && !selector.Contains("/*") && !selector.Contains("expression", StringComparison.OrdinalIgnoreCase);

    /// <summary>http(s) URL on the website's own domain (or a subdomain) — the only URLs a template may insert.</summary>
    public static bool IsHttpUrlOnDomain(string url, string websiteUrl)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var target) || (target.Scheme != Uri.UriSchemeHttp && target.Scheme != Uri.UriSchemeHttps))
            return false;
        if (!Uri.TryCreate(websiteUrl, UriKind.Absolute, out var site)) return false;

        var host = target.Host.ToLowerInvariant();
        var siteHost = site.Host.ToLowerInvariant();
        return host == siteHost || host.EndsWith("." + siteHost, StringComparison.Ordinal) || siteHost.EndsWith("." + host, StringComparison.Ordinal);
    }
}

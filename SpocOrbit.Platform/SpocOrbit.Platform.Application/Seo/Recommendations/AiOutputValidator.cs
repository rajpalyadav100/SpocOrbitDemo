using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using SpocOrbit.Platform.Application.Models.Recommendations;
using SpocOrbit.Platform.Domain.Enum;

namespace SpocOrbit.Platform.Application.Seo.Recommendations;

/// <summary>Outcome of validating raw model output: either a sanitized suggestion or the reason it was rejected (never both).</summary>
public sealed record AiValidationResult(AiSuggestionDto? Suggestion, string? Error)
{
    public bool IsValid => Suggestion is not null;
}

/// <summary>
/// BE-ON-011.3/.4: strict output contract for AI responses. The raw text must be one JSON object with only the known members, must satisfy the shape
/// required by the generation type, and every string is sanitized: output containing active content (script, iframe, javascript: URLs, event handlers)
/// is rejected, remaining HTML tags are stripped, and internal-link targets must stay on the site. Pure.
/// </summary>
public static class AiOutputValidator
{
    private static readonly JsonSerializerOptions Strict = new(JsonSerializerDefaults.Web) { UnmappedMemberHandling = System.Text.Json.Serialization.JsonUnmappedMemberHandling.Disallow };
    private static readonly Regex ActiveContent = new(@"<\s*/?\s*(script|iframe|object|embed|style|link|meta|svg)\b|javascript\s*:|data\s*:\s*text/html|\bon[a-z]+\s*=", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex Tags = new(@"<[^>]{1,500}>", RegexOptions.Compiled);

    public static AiValidationResult Validate(AiGenerationType type, string? raw, string siteUrl, int maxOutputChars)
    {
        if (string.IsNullOrWhiteSpace(raw)) return Fail("The AI response was empty.");
        if (raw.Length > maxOutputChars) return Fail("The AI response exceeded the allowed size.");

        var json = ExtractJson(raw);
        if (json is null) return Fail("The AI response was not a JSON object.");
        json = UnwrapEnvelope(json);

        AiSuggestionDto? parsed;
        try { parsed = JsonSerializer.Deserialize<AiSuggestionDto>(json, Strict); }
        catch (JsonException) { return Fail("The AI response did not match the expected structure."); }
        if (parsed is null) return Fail("The AI response did not match the expected structure.");

        var errors = new List<string>();
        // A title or meta description that is merely too long is shortened at a word boundary rather than discarding the whole
        // suggestion (both are plain text after sanitizing; active content is still rejected).
        var title = Text(parsed.Title, 70, "title", errors, shortenIfTooLong: true);
        var meta = Text(parsed.MetaDescription, 200, "metaDescription", errors, shortenIfTooLong: true);
        var explanation = Text(parsed.Explanation, 2000, "explanation", errors, shortenIfTooLong: true);

        var outline = parsed.Outline?.Select(o => new AiOutlineItem(o.Level, Text(o.Text, 150, "outline.text", errors) ?? string.Empty)).ToList();
        if (outline is not null && (outline.Count > 40 || outline.Any(o => o.Level is < 1 or > 3 || o.Text.Length == 0)))
            errors.Add("outline is invalid.");

        var sections = parsed.Sections?.Select(s => new AiSection(Text(s.Heading, 150, "sections.heading", errors) ?? string.Empty, Text(s.Body, 1500, "sections.body", errors) ?? string.Empty)).ToList();
        if (sections is not null && (sections.Count > 15 || sections.Any(s => s.Heading.Length == 0 || s.Body.Length == 0))) errors.Add("sections are invalid.");

        var faqs = parsed.Faqs?.Select(f => new AiFaq(Text(f.Question, 200, "faqs.question", errors) ?? string.Empty, Text(f.Answer, 800, "faqs.answer", errors) ?? string.Empty)).ToList();
        if (faqs is not null && (faqs.Count > 15 || faqs.Any(f => f.Question.Length == 0 || f.Answer.Length == 0))) errors.Add("faqs are invalid.");

        var links = parsed.Links?.Select(l => new AiLinkSuggestion(Text(l.AnchorText, 100, "links.anchorText", errors) ?? string.Empty, (l.TargetUrl ?? string.Empty).Trim(), Text(l.Reason, 300, "links.reason", errors) ?? string.Empty)).ToList();
        if (links is not null && (links.Count > 20 || links.Any(l => l.AnchorText.Length == 0 || !IsSameSiteTarget(l.TargetUrl, siteUrl)))) errors.Add("links are invalid or point outside the site.");

        if (errors.Count > 0) return Fail(string.Join(" ", errors.Distinct()));

        var suggestion = new AiSuggestionDto(title, meta, outline, sections, faqs, links, explanation);
        var missing = MissingRequired(type, suggestion);
        return missing is null ? new AiValidationResult(suggestion, null) : Fail(missing);
    }

    private static string? MissingRequired(AiGenerationType type, AiSuggestionDto s) => type switch
    {
        AiGenerationType.TitleMeta => string.IsNullOrEmpty(s.Title) || string.IsNullOrEmpty(s.MetaDescription) ? "A title and a meta description are required." : null,
        AiGenerationType.HeadingOutline => s.Outline is not { Count: > 0 } ? "A heading outline is required." : null,
        AiGenerationType.ContentBrief => s.Sections is not { Count: > 0 } ? "Content brief sections are required." : null,
        AiGenerationType.FaqIdeas => s.Faqs is not { Count: > 0 } ? "FAQ items are required." : null,
        AiGenerationType.InternalLinks => s.Links is not { Count: > 0 } ? "Internal link suggestions are required." : null,
        AiGenerationType.Explain => string.IsNullOrEmpty(s.Explanation) ? "An explanation is required." : null,
        _ => string.IsNullOrEmpty(s.Title) && string.IsNullOrEmpty(s.MetaDescription) && s.Outline is not { Count: > 0 } && s.Sections is not { Count: > 0 }
             && s.Faqs is not { Count: > 0 } && s.Links is not { Count: > 0 } ? "The AI response contained no content." : null
    };

    /// <summary>Relative paths and same-host http(s) URLs are on the site; everything else (other hosts, javascript:, protocol-relative) is not.</summary>
    public static bool IsSameSiteTarget(string? target, string siteUrl)
    {
        if (string.IsNullOrWhiteSpace(target) || target.Length > 2048) return false;
        if (target.StartsWith('/') && !target.StartsWith("//", StringComparison.Ordinal)) return !target.Contains('\\');
        if (!Uri.TryCreate(target, UriKind.Absolute, out var uri) || uri.Scheme is not ("http" or "https")) return false;
        return Uri.TryCreate(siteUrl, UriKind.Absolute, out var site) && string.Equals(uri.Host, site.Host, StringComparison.OrdinalIgnoreCase);
    }

    private static string? Text(string? value, int max, string field, List<string> errors, bool shortenIfTooLong = false)
    {
        if (value is null) return null;
        if (ActiveContent.IsMatch(value))
        {
            errors.Add($"{field} contains unsupported active content.");
            return null;
        }
        var clean = new string(Tags.Replace(value, string.Empty).Where(ch => !char.IsControl(ch) || ch is '\n' or '\r' or '\t').ToArray()).Trim();
        if (clean.Length > max && shortenIfTooLong)
        {
            clean = ShortenAtWord(clean, max);
        }
        if (clean.Length > max)
        {
            errors.Add($"{field} is too long.");
            return null;
        }
        return clean.Length == 0 ? null : clean;
    }

    private static string? ExtractJson(string raw)
    {
        var t = raw.Trim();
        var start = t.IndexOf('{');
        var end = t.LastIndexOf('}');
        return start >= 0 && end > start ? t[start..(end + 1)] : null;
    }

    /// <summary>Names a model commonly wraps the requested object in, e.g. {"recommendation": {...}}.</summary>
    private static readonly HashSet<string> EnvelopeNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "recommendation", "suggestion", "result", "data", "output", "response"
    };

    /// <summary>Alternative member names models use for contract members (matched case-insensitively), mapped to the contract name.</summary>
    private static readonly (string Alias, string Canonical)[] MemberAliases =
    {
        ("description", "metaDescription"), ("meta", "metaDescription"), ("meta_description", "metaDescription"),
        ("metaDesc", "metaDescription"), ("seoDescription", "metaDescription"),
        ("seoTitle", "title"), ("pageTitle", "title"), ("metaTitle", "title"), ("meta_title", "title"),
        ("headings", "outline"), ("faq", "faqs"), ("internalLinks", "links"), ("reason", "explanation"), ("rationale", "explanation")
    };

    /// <summary>
    /// Normalises four harmless shapes models produce, then hands the result to the strict contract (unknown members such as a
    /// "toolCall" stay rejected):
    /// 1. an envelope: the object's only member is a known envelope name holding an object, e.g. {"recommendation":{...}} — the
    ///    inner object is used;
    /// 2. an echo: a known envelope name holding plain text or null next to the real members, e.g.
    ///    {"recommendation":"Add a meta description","explanation":"..."} — the echoed member is dropped (its text is never used);
    /// 3. prose only: the object's only member is a known envelope name holding text — it becomes the explanation;
    /// 4. synonyms: a well-known alternative member name (see <see cref="MemberAliases"/>) is renamed to the contract name.
    /// Anything else is returned unchanged.
    /// </summary>
    private static string UnwrapEnvelope(string json)
    {
        try
        {
            if (JsonNode.Parse(json) is not JsonObject root)
            {
                return json;
            }

            if (root.Count == 1)
            {
                var only = root.First();
                if (EnvelopeNames.Contains(only.Key) && only.Value is JsonObject inner)
                {
                    root = inner;
                }
                else if (EnvelopeNames.Contains(only.Key) && only.Value?.GetValueKind() == JsonValueKind.String)
                {
                    // 3. prose only: the model answered with one block of text, e.g. {"recommendation":"To enhance..."}. Use it as the
                    //    explanation (sanitized and length-checked like any explanation). Types that need structured fields (title,
                    //    outline, ...) still fail their required-shape check, because prose is never parsed into those fields.
                    return new JsonObject { ["explanation"] = only.Value!.GetValue<string>() }.ToJsonString();
                }
            }

            var echoes = root
                .Where(m => EnvelopeNames.Contains(m.Key) && (m.Value is null || m.Value.GetValueKind() == JsonValueKind.String))
                .Select(m => m.Key)
                .ToList();
            foreach (var name in echoes)
            {
                root.Remove(name);
            }

            // 4. synonyms: well-known alternative names for a contract member (e.g. "Description" for metaDescription) are renamed,
            //    unless the real member is also present (then the synonym stays and the strict contract rejects the reply).
            foreach (var (alias, canonical) in MemberAliases)
            {
                var key = root.Select(m => m.Key).FirstOrDefault(k => string.Equals(k, alias, StringComparison.OrdinalIgnoreCase));
                if (key is null || root.Any(m => string.Equals(m.Key, canonical, StringComparison.OrdinalIgnoreCase)))
                {
                    continue;
                }
                var value = root[key];
                root.Remove(key);
                root[canonical] = value;
            }
            return root.ToJsonString();
        }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException)
        {
            return json; // the strict deserialization below reports the structural problem
        }
    }

    /// <summary>
    /// Cuts <paramref name="text"/> to at most <paramref name="max"/> characters: at the last sentence end when one falls in the
    /// second half (long explanations), otherwise at the last word break.
    /// </summary>
    private static string ShortenAtWord(string text, int max)
    {
        var cut = text[..max];
        var sentence = cut.LastIndexOfAny(new[] { '.', '!', '?' });
        if (sentence > max / 2)
        {
            return cut[..(sentence + 1)];
        }
        var space = cut.LastIndexOf(' ');
        if (space > max / 2)
        {
            cut = cut[..space];
        }
        return cut.TrimEnd(' ', ',', ';', ':', '-', '|');
    }

    private static AiValidationResult Fail(string error) => new(null, error);
}

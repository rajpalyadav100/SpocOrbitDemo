using System.Text;

namespace SpocOrbit.Platform.Application.Seo.Metadata;

/// <summary>DG-ON-005: normalization used ONLY for comparison (duplicate detection). Original values are always kept for evidence and display.</summary>
public static class MetadataNormalizer
{
    /// <summary>Trim, collapse whitespace runs and compare case-insensitively (invariant culture).</summary>
    public static string Normalize(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return string.Empty;
        var sb = new StringBuilder(value.Length);
        var space = false;
        foreach (var c in value.Trim())
        {
            if (char.IsWhiteSpace(c))
            {
                space = true;
                continue;
            }
            if (space && sb.Length > 0) sb.Append(' ');
            space = false;
            sb.Append(char.ToLowerInvariant(c));
        }
        return sb.ToString();
    }

    /// <summary>Primary language subtag ("en-US" and "en-GB" share "en"); a missing language is its own "und" bucket, so the same text in
    /// different languages is never reported as a duplicate.</summary>
    public static string LanguageBucket(string? language)
    {
        if (string.IsNullOrWhiteSpace(language)) return "und";
        var tag = language.Trim();
        var cut = tag.IndexOfAny(new[] { '-', '_' });
        return (cut > 0 ? tag[..cut] : tag).ToLowerInvariant();
    }

    /// <summary>Length of the value after trimming and collapsing whitespace (what a reader sees).</summary>
    public static int DisplayLength(string? value) =>
        string.IsNullOrWhiteSpace(value) ? 0 : string.Join(' ', value.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)).Length;
}

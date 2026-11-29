using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace SpocOrbit.Platform.Application.Seo.Content;

/// <summary>DG-ON-006: language-agnostic text helpers used ONLY for comparison and counting (originals are kept for evidence). Scripts written
/// without spaces (Han, Kana, Thai) count and shingle per character, so multilingual content is never measured as "one long word".</summary>
public static partial class ContentText
{
    /// <summary>Lowercase (invariant), collapse whitespace; used for hashing and paragraph comparison.</summary>
    public static string Normalize(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return string.Empty;
        return WhitespaceRegex().Replace(value.Trim(), " ").ToLowerInvariant();
    }

    /// <summary>SHA-256 (lowercase hex) of the whole normalized main content; line breaks are folded so markup changes do not alter it.</summary>
    public static string Hash(string? mainText) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(Normalize(mainText)))).ToLowerInvariant();

    /// <summary>Space-less scripts are one token per character; everything else is a letter/digit run.</summary>
    public static IReadOnlyList<string> Tokens(string? text)
    {
        var list = new List<string>();
        if (string.IsNullOrEmpty(text)) return list;

        var run = new StringBuilder();
        void Flush()
        {
            if (run.Length == 0) return;
            list.Add(run.ToString());
            run.Clear();
        }

        foreach (var ch in text.ToLowerInvariant())
        {
            if (IsSpacelessScript(ch))
            {
                Flush();
                list.Add(ch.ToString());
            }
            else if (char.IsLetterOrDigit(ch) || (ch is '\'' or '’' or '-' && run.Length > 0))
            {
                run.Append(ch);
            }
            else
            {
                Flush();
            }
        }
        Flush();
        return list;
    }

    public static int CountWords(string? text) => Tokens(text).Count;

    /// <summary>Non-empty lines of the stored main text: one block-level element per line.</summary>
    public static IReadOnlyList<string> Paragraphs(string? mainText) =>
        string.IsNullOrWhiteSpace(mainText)
            ? Array.Empty<string>()
            : mainText.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    /// <summary>Primary language subtag; a missing language is its own "und" bucket.</summary>
    public static string LanguageBucket(string? language)
    {
        if (string.IsNullOrWhiteSpace(language)) return "und";
        var tag = language.Trim();
        var cut = tag.IndexOfAny(new[] { '-', '_' });
        return (cut > 0 ? tag[..cut] : tag).ToLowerInvariant();
    }

    /// <summary>Sorted, distinct 64-bit hashes of k-token shingles, capped to the <paramref name="cap"/> smallest (bottom-k sketch).</summary>
    public static ulong[] Shingles(IReadOnlyList<string> tokens, int k, int cap)
    {
        if (tokens.Count < k) return Array.Empty<ulong>();
        var token = new ulong[tokens.Count];
        for (var i = 0; i < tokens.Count; i++) token[i] = Fnv(tokens[i]);

        var set = new HashSet<ulong>();
        for (var i = 0; i + k <= token.Length; i++)
        {
            ulong h = 14695981039346656037UL;
            for (var j = 0; j < k; j++) h = unchecked((h ^ token[i + j]) * 1099511628211UL);
            set.Add(Mix(h));
        }
        var all = set.ToArray();
        Array.Sort(all);
        return all.Length <= cap ? all : all[..cap];
    }

    /// <summary>Jaccard similarity of two sorted distinct hash arrays (0-1).</summary>
    public static double Jaccard(ulong[] a, ulong[] b)
    {
        if (a.Length == 0 || b.Length == 0) return 0;
        int i = 0, j = 0, inter = 0;
        while (i < a.Length && j < b.Length)
        {
            if (a[i] == b[j]) { inter++; i++; j++; }
            else if (a[i] < b[j]) i++;
            else j++;
        }
        var union = a.Length + b.Length - inter;
        return union == 0 ? 0 : (double)inter / union;
    }

    private static bool IsSpacelessScript(char c) =>
        c is >= '一' and <= '鿿' or >= '㐀' and <= '䶿' // Han
        || c is >= '぀' and <= 'ヿ'                              // Hiragana, Katakana
        || c is >= '฀' and <= '๿';                             // Thai

    private static ulong Fnv(string s)
    {
        ulong h = 14695981039346656037UL;
        foreach (var c in s) h = unchecked((h ^ c) * 1099511628211UL);
        return h;
    }

    private static ulong Mix(ulong x)
    {
        unchecked
        {
            x ^= x >> 30; x *= 0xbf58476d1ce4e5b9UL;
            x ^= x >> 27; x *= 0x94d049bb133111ebUL;
            return x ^ (x >> 31);
        }
    }

    [GeneratedRegex("\\s+")]
    private static partial Regex WhitespaceRegex();
}

using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using SpocOrbit.Platform.Application.Configuration;
using SpocOrbit.Platform.Application.Models.Cms;
using SpocOrbit.Platform.Domain.Enum;

namespace SpocOrbit.Platform.Application.Cms;

/// <summary>
/// BE-ON-015: pure CMS change rules (no I/O): preview version hash, proposed-value validation, word-level difference, host matching and the
/// recommendation-to-field mapping. The hash ties an approval to the exact previewed change.
/// </summary>
public static class CmsRules
{
    public const int MaxIdempotencyKeyLength = 100;
    public const int MaxNameLength = 120;
    public const int MaxDiffWords = 300;

    private static readonly Regex HtmlTag = new("<[^>]+>", RegexOptions.Compiled);
    private static readonly Regex CredentialRefPattern = new("^[A-Za-z0-9_-]{1,100}$", RegexOptions.Compiled);

    /// <summary>True for a credential reference that is a plain token (so it can be used safely as a configuration key segment).</summary>
    public static bool IsValidCredentialRef(string? value) => value is not null && CredentialRefPattern.IsMatch(value);

    /// <summary>SHA-256 (hex) over connection, resource, field, before and proposed values. Any change of the CMS value or the proposal changes it.</summary>
    public static string ComputeHash(Guid connectionId, string resourceId, CmsChangeType field, string before, string proposed)
    {
        var payload = string.Join('\u001f', "cms-change-v1", connectionId.ToString("N"), resourceId, field.ToString(), before, proposed);
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(payload))).ToLowerInvariant();
    }

    /// <summary>Content rules for a proposed value; an empty list means valid. Runs before any CMS write.</summary>
    public static IReadOnlyList<string> ValidateProposed(CmsChangeType field, string? proposed, string? before, CmsOptions options)
    {
        var errors = new List<string>();
        var value = proposed?.Trim() ?? string.Empty;
        if (value.Length == 0)
        {
            errors.Add("The proposed value is required.");
            return errors;
        }

        var max = field == CmsChangeType.PageTitle ? options.MaxTitleLength : options.MaxMetaDescriptionLength;
        if (value.Length > max) errors.Add($"The proposed value must be at most {max} characters.");
        if (value.Any(char.IsControl)) errors.Add("The proposed value must not contain control characters.");
        if (HtmlTag.IsMatch(value)) errors.Add("The proposed value must be plain text without HTML.");
        if (string.Equals(value, before?.Trim(), StringComparison.Ordinal)) errors.Add("The proposed value is identical to the current CMS value.");
        return errors;
    }

    /// <summary>The CMS fields a recommendation proposes, taken from its stored suggestion. Only TitleMeta recommendations map to CMS fields.</summary>
    public static IReadOnlyList<(CmsChangeType Field, string Value)> ProposedFields(string recommendationType, string? title, string? metaDescription)
    {
        var list = new List<(CmsChangeType, string)>();
        if (!string.Equals(recommendationType, "TitleMeta", StringComparison.Ordinal)) return list;
        if (!string.IsNullOrWhiteSpace(title)) list.Add((CmsChangeType.PageTitle, title.Trim()));
        if (!string.IsNullOrWhiteSpace(metaDescription)) list.Add((CmsChangeType.MetaDescription, metaDescription.Trim()));
        return list;
    }

    /// <summary>True when both URLs share a host (a leading "www." is ignored). Used for website, page and CMS ownership.</summary>
    public static bool SameHost(string? a, string? b)
    {
        if (!Uri.TryCreate(a, UriKind.Absolute, out var x) || !Uri.TryCreate(b, UriKind.Absolute, out var y)) return false;
        return string.Equals(NormalizeHost(x.Host), NormalizeHost(y.Host), StringComparison.OrdinalIgnoreCase);
    }

    private static string NormalizeHost(string host) => host.StartsWith("www.", StringComparison.OrdinalIgnoreCase) ? host[4..] : host;

    /// <summary>A CMS site identifier must be an absolute https URL without credentials, query or fragment.</summary>
    public static bool TryNormalizeSiteIdentifier(string? value, out string normalized)
    {
        normalized = string.Empty;
        if (!Uri.TryCreate(value?.Trim(), UriKind.Absolute, out var uri)) return false;
        if (uri.Scheme != Uri.UriSchemeHttps || !string.IsNullOrEmpty(uri.UserInfo) || !string.IsNullOrEmpty(uri.Query) || !string.IsNullOrEmpty(uri.Fragment)) return false;
        normalized = uri.GetLeftPart(UriPartial.Path).TrimEnd('/');
        return true;
    }

    /// <summary>Word-level difference between the current and proposed value (Equal / Removed / Added segments).</summary>
    public static CmsDiffDto Diff(string before, string after)
    {
        var a = before.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var b = after.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var changed = !string.Equals(before, after, StringComparison.Ordinal);
        if (a.Length > MaxDiffWords || b.Length > MaxDiffWords)
        {
            return new CmsDiffDto(changed, before.Length, after.Length, new[] { new CmsDiffSegment("Removed", before), new CmsDiffSegment("Added", after) });
        }

        var lcs = new int[a.Length + 1, b.Length + 1];
        for (var i = a.Length - 1; i >= 0; i--)
        {
            for (var j = b.Length - 1; j >= 0; j--)
            {
                lcs[i, j] = a[i] == b[j] ? lcs[i + 1, j + 1] + 1 : Math.Max(lcs[i + 1, j], lcs[i, j + 1]);
            }
        }

        var segments = new List<CmsDiffSegment>();
        int x = 0, y = 0;
        while (x < a.Length && y < b.Length)
        {
            if (a[x] == b[y]) { Append(segments, "Equal", a[x]); x++; y++; }
            else if (lcs[x + 1, y] >= lcs[x, y + 1]) { Append(segments, "Removed", a[x]); x++; }
            else { Append(segments, "Added", b[y]); y++; }
        }
        for (; x < a.Length; x++) Append(segments, "Removed", a[x]);
        for (; y < b.Length; y++) Append(segments, "Added", b[y]);

        return new CmsDiffDto(changed, before.Length, after.Length, segments);
    }

    private static void Append(List<CmsDiffSegment> segments, string kind, string word)
    {
        if (segments.Count > 0 && segments[^1].Kind == kind) segments[^1] = segments[^1] with { Text = segments[^1].Text + " " + word };
        else segments.Add(new CmsDiffSegment(kind, word));
    }
}

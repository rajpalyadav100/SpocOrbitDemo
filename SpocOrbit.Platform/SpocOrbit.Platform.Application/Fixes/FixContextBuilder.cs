using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using SpocOrbit.Platform.Application.Models.Problems;
using SpocOrbit.Platform.Domain.Enum;

namespace SpocOrbit.Platform.Application.Fixes;

/// <summary>Turns a stored finding into the deterministic <see cref="FixContext"/> templates work from. Evidence was
/// already sanitized and size-limited when it was stored; it is still treated as untrusted here.</summary>
public static class FixContextBuilder
{
    public static FixContext Build(ProblemDetailRow finding, ProblemSource source, string websiteName, string websiteUrl)
    {
        var elements = new List<FixElement>();
        var truncated = false;
        var total = 0;

        if (!string.IsNullOrWhiteSpace(finding.EvidenceJson))
        {
            try
            {
                using var doc = JsonDocument.Parse(finding.EvidenceJson);
                var root = doc.RootElement;
                truncated = root.TryGetProperty("elementsTruncated", out var t) && t.ValueKind == JsonValueKind.True;
                total = root.TryGetProperty("elementCount", out var c) && c.TryGetInt32(out var n) ? n : 0;

                if (root.TryGetProperty("elements", out var list) && list.ValueKind == JsonValueKind.Array)
                {
                    foreach (var e in list.EnumerateArray())
                    {
                        var target = e.TryGetProperty("target", out var tg) && tg.ValueKind == JsonValueKind.Array
                            ? tg.EnumerateArray().Where(x => x.ValueKind == JsonValueKind.String).Select(x => x.GetString() ?? string.Empty).ToList()
                            : new List<string>();
                        var html = e.TryGetProperty("html", out var h) && h.ValueKind == JsonValueKind.String ? h.GetString() ?? string.Empty : string.Empty;
                        var summary = e.TryGetProperty("failureSummary", out var f) && f.ValueKind == JsonValueKind.String ? f.GetString() : null;
                        elements.Add(new FixElement(target, html, summary));
                    }
                }
            }
            catch (JsonException)
            {
                // Unreadable evidence is treated as missing evidence (guidance only), never as a reason to fail.
                elements.Clear();
            }
        }
        else if (source == ProblemSource.Accessibility && (finding.Selector is not null || finding.Evidence is not null))
        {
            // Findings stored before structured evidence existed carry one selector and one snippet.
            elements.Add(new FixElement(finding.Selector is null ? Array.Empty<string>() : new[] { finding.Selector },
                finding.Evidence ?? string.Empty, null));
        }

        return new FixContext(
            finding.RuleCode, source, finding.Id, finding.Fingerprint, finding.Url, websiteName, websiteUrl,
            finding.Description, finding.Evidence, finding.ReviewType, finding.ChangeStatus, finding.IsCurrent,
            truncated, Math.Max(total, elements.Count), elements, finding.HelpUrl);
    }

    /// <summary>SHA-256 (lower-case hex) of the evidence the fix was built from: part of the cache key, so changed
    /// evidence produces a new recommendation instead of returning a stale one.</summary>
    public static string EvidenceHash(ProblemDetailRow finding)
    {
        var material = finding.EvidenceJson ?? $"{finding.Evidence}|{finding.Selector}";
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(material))).ToLowerInvariant();
    }
}

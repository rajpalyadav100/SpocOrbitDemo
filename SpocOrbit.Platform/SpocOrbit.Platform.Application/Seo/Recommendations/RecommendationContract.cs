using System.Text;
using SpocOrbit.Platform.Application.Models.Recommendations;
using SpocOrbit.Platform.Domain.Enum;

namespace SpocOrbit.Platform.Application.Seo.Recommendations;

/// <summary>
/// BE-ON-011: pure helpers that adapt stored values to the DG-ON-011 UI contract: type/source labels and legacy-value normalization, the actions and statuses
/// the caller may use (decided on the server, never by the UI), AI text formatting, site-host validation and CSV cell safety.
/// </summary>
public static class RecommendationContract
{
    /// <summary>Owner and Admin may approve, dismiss, delete, run bulk actions and edit settings (matches the OrgAdmin policy).</summary>
    public static bool IsAdmin(IEnumerable<string> roles) => roles.Any(r => r is "Owner" or "Admin");

    /// <summary>Approved and Dismissed are restricted states: only an admin may set them (single, bulk or via the edit form).</summary>
    public static bool RequiresAdmin(RecommendationStatus status) => status is RecommendationStatus.Approved or RecommendationStatus.Dismissed;

    /// <summary>Legacy V041 values (TitleOptimization, MetaDescription) are reported as the single TitleMeta type.</summary>
    public static string NormalizeType(string? stored) => stored switch
    {
        null or "" => nameof(RecommendationType.Other),
        "TitleOptimization" or "MetaDescription" => nameof(RecommendationType.TitleMeta),
        _ => stored
    };

    /// <summary>The legacy V041 value RuleAi is reported as RuleAndAi.</summary>
    public static string NormalizeSource(string? stored) => stored switch { null or "" => nameof(RecommendationSource.Manual), "RuleAi" => nameof(RecommendationSource.RuleAndAi), _ => stored };

    public static string TypeLabel(string type) => NormalizeType(type) switch
    {
        "TitleMeta" => "Title & Meta",
        "HeadingOutline" => "Heading / Structure",
        "ContentBrief" => "Content Brief",
        "FaqIdeas" => "FAQ Ideas",
        "InternalLinks" => "Internal Links",
        _ => "Other"
    };

    public static IReadOnlyList<string> AllowedActions(string status, bool isAdmin, bool hasFindings)
    {
        if (!Enum.TryParse<RecommendationStatus>(status, out var s)) return new[] { "copy" };
        var actions = new List<string> { "copy" };
        var editable = s is RecommendationStatus.Pending or RecommendationStatus.InReview;
        if (editable) { actions.Add("edit"); actions.Add("restore"); }
        if (isAdmin && RecommendationTransitions.IsAllowed(s, RecommendationStatus.Approved)) actions.Add("approve");
        if (isAdmin && RecommendationTransitions.IsAllowed(s, RecommendationStatus.Dismissed)) actions.Add("dismiss");
        if (RecommendationTransitions.IsAllowed(s, RecommendationStatus.InReview)) actions.Add("review");
        if (RecommendationTransitions.IsAllowed(s, RecommendationStatus.Completed)) actions.Add("complete");
        if (hasFindings && s is not (RecommendationStatus.Dismissed or RecommendationStatus.Completed)) actions.Add("createFixTask");
        return actions;
    }

    /// <summary>The current status plus every status the caller may move to next.</summary>
    public static IReadOnlyList<string> AllowedStatuses(string status, bool isAdmin)
    {
        if (!Enum.TryParse<RecommendationStatus>(status, out var s)) return new[] { status };
        var list = new List<string> { s.ToString() };
        foreach (var next in Enum.GetValues<RecommendationStatus>())
            if (RecommendationTransitions.IsAllowed(s, next) && (isAdmin || !RequiresAdmin(next))) list.Add(next.ToString());
        return list;
    }

    public static RecommendationListItemDto Enrich(RecommendationListItemDto item, bool isAdmin) =>
        item with { AllowedActions = AllowedActions(item.Status, isAdmin, false) };

    public static RecommendationDetailDto Enrich(RecommendationDetailDto d, bool isAdmin) =>
        d with { AllowedActions = AllowedActions(d.Status, isAdmin, d.LinkedIssueIds.Count > 0), AllowedStatuses = AllowedStatuses(d.Status, isAdmin) };

    /// <summary>True when the page URL is http(s) and on the website's host, so a client cannot attach recommendations or AI context to a foreign site.</summary>
    public static bool IsOnSite(string siteUrl, string pageUrl) =>
        Uri.TryCreate(siteUrl, UriKind.Absolute, out var site) && Uri.TryCreate((pageUrl ?? string.Empty).Trim(), UriKind.Absolute, out var page)
        && page.Scheme is "http" or "https" && string.Equals(site.Host, page.Host, StringComparison.OrdinalIgnoreCase);

    /// <summary>Readable rule title derived from the rule code (e.g. SEO_TITLE_SHORT becomes "Title short").</summary>
    public static string RuleTitle(string ruleCode)
    {
        var text = (ruleCode ?? string.Empty).Replace("SEO_", string.Empty, StringComparison.OrdinalIgnoreCase).Replace('_', ' ').Replace('-', ' ').Trim().ToLowerInvariant();
        return text.Length == 0 ? "SEO issue" : char.ToUpperInvariant(text[0]) + text[1..];
    }

    /// <summary>Flat text of a structured AI suggestion for display and copying.</summary>
    public static string FormatContent(AiSuggestionDto s)
    {
        var sb = new StringBuilder();
        if (!string.IsNullOrEmpty(s.Title)) sb.AppendLine($"Title: {s.Title}");
        if (!string.IsNullOrEmpty(s.MetaDescription)) sb.AppendLine($"Meta description: {s.MetaDescription}");
        if (s.Outline is { Count: > 0 }) foreach (var o in s.Outline) sb.AppendLine($"{new string(' ', (o.Level - 1) * 2)}H{o.Level}: {o.Text}");
        if (s.Sections is { Count: > 0 }) foreach (var x in s.Sections) sb.AppendLine($"{x.Heading}\n{x.Body}\n");
        if (s.Faqs is { Count: > 0 }) foreach (var f in s.Faqs) sb.AppendLine($"Q: {f.Question}\nA: {f.Answer}\n");
        if (s.Links is { Count: > 0 }) foreach (var l in s.Links) sb.AppendLine($"- {l.AnchorText} -> {l.TargetUrl} ({l.Reason})");
        return sb.ToString().Trim();
    }

    /// <summary>Strips HTML tags and control characters from client-supplied text and caps its length. Stored text is plain text only.</summary>
    public static string SanitizeText(string value, int maxChars)
    {
        var noTags = System.Text.RegularExpressions.Regex.Replace(value, "<[^>]{0,500}>", string.Empty);
        var clean = new string(noTags.Where(ch => !char.IsControl(ch) || ch is '\n' or '\r' or '\t').ToArray()).Trim();
        return clean.Length > maxChars ? clean[..maxChars] : clean;
    }

    /// <summary>CSV cell with quoting and spreadsheet-formula neutralization (a leading = + - @ is prefixed so it is never executed).</summary>
    public static string CsvCell(string? value)
    {
        var v = value ?? string.Empty;
        if (v.Length > 0 && v[0] is '=' or '+' or '-' or '@' or '\t' or '\r') v = "'" + v;
        return "\"" + v.Replace("\"", "\"\"") + "\"";
    }
}

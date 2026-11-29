using System.Text.Json;
using SpocOrbit.Platform.Application.Models.OnPageReports;
using SpocOrbit.Platform.Domain.Enum;

namespace SpocOrbit.Platform.Application.Seo.Reports;

/// <summary>
/// DG-ON-014 F1.1: code-defined registry of the On-Page SEO report types (the repo's convention for versioned catalogs, see SitemapRuleCatalog).
/// It adds report types without touching the weekly-report / notification report types.
/// </summary>
public static class OnPageReportCatalog
{
    private static readonly OnPageReportSection[] AllSections = Enum.GetValues<OnPageReportSection>();
    private static readonly OnPageReportFormat[] AllFormats = { OnPageReportFormat.Pdf, OnPageReportFormat.Csv };

    private sealed record Entry(OnPageReportType Type, string Name, string Description, OnPageReportSection[] Sections, OnPageReportSection[] Defaults);

    private static readonly Entry[] Entries =
    {
        new(OnPageReportType.FullOnPage, "Full On-Page SEO Report", "Every section of the selected audit.", AllSections, AllSections),
        new(OnPageReportType.Custom, "Custom Report", "Choose the sections to include.", AllSections, Array.Empty<OnPageReportSection>()),
        new(OnPageReportType.TechnicalIssues, "Technical Issues Report", "Technical SEO issues of the audit.",
            new[] { OnPageReportSection.Summary, OnPageReportSection.TechnicalIssues }, new[] { OnPageReportSection.Summary, OnPageReportSection.TechnicalIssues }),
        new(OnPageReportType.Metadata, "Metadata Report", "Titles, descriptions, canonicals and headings.",
            new[] { OnPageReportSection.Summary, OnPageReportSection.Metadata }, new[] { OnPageReportSection.Summary, OnPageReportSection.Metadata }),
        new(OnPageReportType.Content, "Content Report", "Content quality and relevance signals.",
            new[] { OnPageReportSection.Summary, OnPageReportSection.Content }, new[] { OnPageReportSection.Summary, OnPageReportSection.Content }),
        new(OnPageReportType.Links, "Links Report", "Internal links, broken links, redirects and orphan candidates.",
            new[] { OnPageReportSection.Summary, OnPageReportSection.Links }, new[] { OnPageReportSection.Summary, OnPageReportSection.Links }),
        new(OnPageReportType.Sitemap, "Sitemap Report", "Sitemap discovery, validation and crawl discrepancies.",
            new[] { OnPageReportSection.Summary, OnPageReportSection.Sitemap }, new[] { OnPageReportSection.Summary, OnPageReportSection.Sitemap }),
        new(OnPageReportType.Performance, "Performance Report", "Core Web Vitals and performance measurements.",
            new[] { OnPageReportSection.Summary, OnPageReportSection.Performance }, new[] { OnPageReportSection.Summary, OnPageReportSection.Performance }),
        new(OnPageReportType.DetailedPageIssues, "Detailed Page Issues Report", "Page-level issues across technical, metadata, content and link checks.",
            new[] { OnPageReportSection.TechnicalIssues, OnPageReportSection.Metadata, OnPageReportSection.Content, OnPageReportSection.Links },
            new[] { OnPageReportSection.TechnicalIssues, OnPageReportSection.Metadata, OnPageReportSection.Content, OnPageReportSection.Links })
    };

    public static IReadOnlyList<OnPageReportTypeDto> ListTypes() =>
        Entries.Select(e => new OnPageReportTypeDto(e.Type.ToString(), e.Name, e.Description,
            e.Sections.Select(OnPageReportRules.SectionKey).ToList(), e.Defaults.Select(OnPageReportRules.SectionKey).ToList(),
            AllFormats.Select(f => f.ToString()).ToList())).ToList();

    public static IReadOnlyList<OnPageReportSectionOptionDto> ListSections() =>
        AllSections.Select(s => new OnPageReportSectionOptionDto(OnPageReportRules.SectionKey(s), SectionName(s))).ToList();

    public static IReadOnlyList<string> ListFormats() => AllFormats.Select(f => f.ToString()).ToList();

    public static string TypeName(OnPageReportType type) => Entries.First(e => e.Type == type).Name;

    public static string SectionName(OnPageReportSection section) => section switch
    {
        OnPageReportSection.TechnicalIssues => "Technical Issues",
        _ => section.ToString()
    };

    /// <summary>
    /// Resolves the sections of a request: an empty selection takes the type's defaults (Custom has none and must choose),
    /// every selected section must be allowed for the type. Returns the distinct sections in report order, or the error message.
    /// </summary>
    public static (IReadOnlyList<OnPageReportSection>? Sections, string? Error) ResolveSections(OnPageReportType type, IReadOnlyList<string>? requested)
    {
        var entry = Entries.First(e => e.Type == type);
        var picked = new HashSet<OnPageReportSection>();

        if (requested is null || requested.Count == 0)
        {
            foreach (var section in entry.Defaults) picked.Add(section);
        }
        else
        {
            foreach (var key in requested)
            {
                if (!OnPageReportRules.TryParseSection(key, out var section))
                {
                    return (null, $"'{key}' is not a supported report section.");
                }
                if (!entry.Sections.Contains(section))
                {
                    return (null, $"The section '{key}' is not available for the {entry.Name}.");
                }
                picked.Add(section);
            }
        }

        return picked.Count == 0
            ? (null, "Select at least one report section.")
            : (picked.OrderBy(s => (int)s).ToList(), null);
    }

    /// <summary>Formats are the same for every type today; kept here so a type can narrow them later without touching callers.</summary>
    public static bool IsFormatSupported(OnPageReportType type, OnPageReportFormat format) => AllFormats.Contains(format);
}

/// <summary>DG-ON-014 F1.7: the allowed report status transitions (pure, shared by the service and the worker).</summary>
public static class OnPageReportStateMachine
{
    public static bool CanTransition(OnPageReportStatus from, OnPageReportStatus to) => (from, to) switch
    {
        (OnPageReportStatus.Queued, OnPageReportStatus.Processing) => true,
        (OnPageReportStatus.Queued, OnPageReportStatus.Cancelled) => true,
        (OnPageReportStatus.Processing, OnPageReportStatus.Finalizing) => true,
        (OnPageReportStatus.Processing, OnPageReportStatus.Failed) => true,
        (OnPageReportStatus.Processing, OnPageReportStatus.Cancelled) => true,
        (OnPageReportStatus.Finalizing, OnPageReportStatus.Completed) => true,
        (OnPageReportStatus.Finalizing, OnPageReportStatus.Failed) => true,
        (OnPageReportStatus.Finalizing, OnPageReportStatus.Cancelled) => true,
        _ => false
    };

    public static bool IsTerminal(OnPageReportStatus status) =>
        status is OnPageReportStatus.Completed or OnPageReportStatus.Failed or OnPageReportStatus.Cancelled;
}

/// <summary>DG-ON-014 F1.7: the status-transition history stored as JSON on the report row.</summary>
public static class OnPageReportHistory
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public static string Append(string? existingJson, OnPageReportStatus status, DateTimeOffset at, string? note) =>
        Append(existingJson, status.ToString(), at, note);

    /// <summary>DG-ON-014 Flow 2: the same history for export jobs, whose statuses (for example Archived) are not <see cref="OnPageReportStatus"/> values.</summary>
    public static string Append(string? existingJson, string status, DateTimeOffset at, string? note)
    {
        var entries = Parse(existingJson).ToList();
        entries.Add(new OnPageReportStatusEntryDto(status, at, note));
        return JsonSerializer.Serialize(entries, Json);
    }

    public static IReadOnlyList<OnPageReportStatusEntryDto> Parse(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return Array.Empty<OnPageReportStatusEntryDto>();
        try
        {
            return JsonSerializer.Deserialize<List<OnPageReportStatusEntryDto>>(json, Json) ?? new List<OnPageReportStatusEntryDto>();
        }
        catch (JsonException)
        {
            return Array.Empty<OnPageReportStatusEntryDto>();
        }
    }
}

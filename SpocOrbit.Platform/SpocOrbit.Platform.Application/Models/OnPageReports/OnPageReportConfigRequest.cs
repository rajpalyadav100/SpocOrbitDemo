using FluentValidation;

namespace SpocOrbit.Platform.Application.Models.OnPageReports;

/// <summary>DG-ON-014 F1.2: the report configuration shared by the validate and create requests. The organization is never part of it.</summary>
public abstract class OnPageReportConfigRequest
{
    public Guid WebsiteId { get; set; }
    /// <summary>The audit run: the id of the audit history entry (audit snapshot) the report is built from.</summary>
    public Guid AuditRunId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string ReportType { get; set; } = string.Empty;
    public List<string>? Sections { get; set; }
    public string Format { get; set; } = string.Empty;
    public DateTimeOffset? DateFrom { get; set; }
    public DateTimeOffset? DateTo { get; set; }
    public string? PageScope { get; set; }
    public string? Severity { get; set; }
    public string? Category { get; set; }

    public OnPageReportConfig ToConfig() =>
        new(WebsiteId, AuditRunId, Name, ReportType, Sections, Format, DateFrom, DateTo, PageScope, Severity, Category);
}

/// <summary>Shape rules for <see cref="OnPageReportConfigRequest"/> (the business rules live in the service).</summary>
public static class OnPageReportConfigRules
{
    public static void Apply<T>(AbstractValidator<T> v) where T : OnPageReportConfigRequest
    {
        v.RuleFor(x => x.WebsiteId).NotEmpty();
        v.RuleFor(x => x.AuditRunId).NotEmpty();
        v.RuleFor(x => x.Name).NotEmpty().MaximumLength(OnPageReportRules.MaxNameLength);
        v.RuleFor(x => x.ReportType).Must(t => OnPageReportRules.TryParseType(t, out _)).WithMessage("Choose a supported report type.");
        v.RuleFor(x => x.Format).Must(f => OnPageReportRules.TryParseFormat(f, out _)).WithMessage("Choose a supported export format (Pdf or Csv).");
        v.RuleFor(x => x.Sections).Must(s => s is null || s.Count <= 20).WithMessage("Too many sections.");
        v.RuleForEach(x => x.Sections).Must(s => OnPageReportRules.TryParseSection(s, out _)).WithMessage("'{PropertyValue}' is not a supported report section.");
        v.RuleFor(x => x.Severity).Must(s => string.IsNullOrWhiteSpace(s) || OnPageReportRules.Severities.Contains(s, StringComparer.OrdinalIgnoreCase))
            .WithMessage("Severity must be Critical, High, Medium or Low.");
        v.RuleFor(x => x.Category).MaximumLength(100);
        v.RuleFor(x => x.PageScope).MaximumLength(OnPageReportRules.MaxPageScopeLength);
        v.RuleFor(x => x).Must(x => x.DateFrom is null || x.DateTo is null || x.DateFrom <= x.DateTo).WithMessage("'DateFrom' must not be after 'DateTo'.");
    }
}

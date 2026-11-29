namespace SpocOrbit.Platform.Domain.Enum;

/// <summary>Which scanner produced a problem. Not persisted — computed from which table a row
/// came from (seo_findings vs a11y_findings) when the dashboard query runs.</summary>
public enum ProblemSource
{
    Seo = 0,
    Accessibility = 1
}

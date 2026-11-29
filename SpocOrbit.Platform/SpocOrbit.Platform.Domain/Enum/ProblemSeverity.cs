namespace SpocOrbit.Platform.Domain.Enum;

/// <summary>Same three-level shape as SeoSeverity/A11ySeverity by design (both scanners already
/// agree on Info/Warning/Error) — kept as its own type so the dashboard isn't coupled to either
/// scanner's domain enum.</summary>
public enum ProblemSeverity
{
    Info = 0,
    Warning = 1,
    Error = 2
}

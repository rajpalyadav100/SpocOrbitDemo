namespace SpocOrbit.Platform.Application.Configuration;

/// <summary>Hard limits of the main dashboard (BE-DASH-001). Part of the API contract: validators reject anything above them.</summary>
public static class DashboardLimits
{
    public const int MaxPageSize = 50;
    public const int MaxRangeDays = 90;
    public const int MaxActivityItems = 50;
}

/// <summary>Tunables bound from the "Dashboard" config section (BE-DASH-001). Every default works without any setting.</summary>
public sealed class DashboardOptions
{
    public const string SectionName = "Dashboard";

    /// <summary>How long an aggregate stays cached per organization + website + range + timezone + role scope.</summary>
    public int CacheSeconds { get; set; } = 30;

    /// <summary>Default period (days, ending today in the requested timezone) when no range is given.</summary>
    public int DefaultRangeDays { get; set; } = 30;

    /// <summary>Command timeout for dashboard aggregate queries.</summary>
    public int StatementTimeoutSeconds { get; set; } = 10;
}

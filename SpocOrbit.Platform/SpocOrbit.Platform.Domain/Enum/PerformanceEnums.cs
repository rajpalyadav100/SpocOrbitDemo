namespace SpocOrbit.Platform.Domain.Enum;

/// <summary>DG-ON-012: Lab (simulated, Lighthouse) vs Field (real users, CrUX). The two are stored and shown separately and never merged. Persisted as the name.</summary>
public enum PerformanceMeasurementType
{
    Lab = 0,
    Field = 1
}

/// <summary>DG-ON-012: device a measurement was taken for. Providers measure Mobile and Desktop only; Tablet and Unknown exist for stored or future data. Persisted as the name.</summary>
public enum PerformanceDevice
{
    Mobile = 0,
    Desktop = 1,
    Tablet = 2,
    Unknown = 3
}

/// <summary>DG-ON-012: classification of one metric value against the published Core Web Vitals thresholds. A metric that is not available has no rating (null), never a rating. Persisted as the name.</summary>
public enum PerformanceRating
{
    Good = 0,
    NeedsImprovement = 1,
    Poor = 2
}

namespace SpocOrbit.Platform.Domain.Enum;

/// <summary>BE-ON-009: outcome of reading one structured-data block. Ordered by severity so the worst status of a page is its MAX. Persisted as tinyint.</summary>
public enum StructuredDataParsingStatus
{
    Valid = 0,
    Unsupported = 1,
    Invalid = 2,
    Failed = 3
}

/// <summary>BE-ON-009: outcome of schema property validation, separate from parsing. Ordered by severity (MAX = worst). Persisted as tinyint.</summary>
public enum StructuredDataValidationStatus
{
    Valid = 0,
    NotValidated = 1,
    Warning = 2,
    Invalid = 3
}

/// <summary>BE-ON-009: informational rich-result eligibility against the maintained requirements. Never a guarantee that a rich result is shown. Persisted as tinyint.</summary>
public enum StructuredDataRichResult
{
    NotEvaluated = 0,
    Unknown = 1,
    Eligible = 2,
    NotEligible = 3
}

/// <summary>BE-ON-009: whether the detected schema type is covered by the maintained definitions. Persisted as tinyint.</summary>
public enum StructuredDataTypeSupport
{
    Unknown = 0,
    Supported = 1,
    Unsupported = 2
}

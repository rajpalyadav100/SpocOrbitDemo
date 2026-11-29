namespace SpocOrbit.Platform.Domain.Enum;

/// <summary>BE-ON-010: role of a keyword on a page. Persisted as its name.</summary>
public enum KeywordMappingType { Primary, Secondary }

/// <summary>BE-ON-010: lifecycle of a mapping. Archived mappings are kept for history and never count as active.</summary>
public enum KeywordMappingStatus { Active, Archived }

/// <summary>BE-ON-010: where a mapping came from.</summary>
public enum KeywordMappingSource { Manual, Import, Suggested }

/// <summary>BE-ON-010: search intent label. Only set when classification (or the user) provides it.</summary>
public enum SearchIntent { Informational, Commercial, Transactional, Navigational }

/// <summary>BE-ON-010: review state of a cannibalization candidate.</summary>
public enum CannibalizationStatus { Open, InReview, Accepted, Dismissed, Resolved }

/// <summary>BE-ON-010: advisory impact of a candidate (derived from the detected signals, not a ranking prediction).</summary>
public enum CannibalizationImpact { Low, Medium, High }

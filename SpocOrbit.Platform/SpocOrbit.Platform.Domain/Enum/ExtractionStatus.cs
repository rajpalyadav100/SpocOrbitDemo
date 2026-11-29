namespace SpocOrbit.Platform.Domain.Enum;

/// <summary>
/// DG-ON-003: state of HTML extraction for one crawled page. Persisted as a tinyint in <c>SEO_PageFacts.extraction_status</c>
/// (CHECK constraint 0..3) - never renumber. Missing HTML elements are NOT a failure: the page is still <see cref="Completed"/>.
/// </summary>
public enum ExtractionStatus
{
    /// <summary>Waiting for extraction.</summary>
    Pending = 0,
    /// <summary>Extraction completed successfully (elements may legitimately be absent).</summary>
    Completed = 1,
    /// <summary>The parser or fetch failed; safe error code/message are stored.</summary>
    Failed = 2,
    /// <summary>Intentionally skipped (non-HTML or empty response).</summary>
    Skipped = 3
}

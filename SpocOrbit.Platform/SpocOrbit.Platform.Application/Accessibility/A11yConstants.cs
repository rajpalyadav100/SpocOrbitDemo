namespace SpocOrbit.Platform.Application.Accessibility;

/// <summary>BE-A11Y-001: per-page accessibility scan status stored on <c>crawl_pages.a11y_status</c>.</summary>
public static class A11yScanStatus
{
    public const string NotScanned = "NotScanned";
    public const string Scanned = "Scanned";
    public const string Failed = "Failed";
    public const string SkippedNotEntitled = "SkippedNotEntitled";
    public const string SkippedUnverified = "SkippedUnverified";
    public const string SkippedNotHtml = "SkippedNotHtml";
    public const string SkippedPageError = "SkippedPageError";
    public const string SkippedDisabled = "SkippedDisabled";

    public static readonly IReadOnlyList<string> All = new[]
    {
        NotScanned, Scanned, Failed, SkippedNotEntitled, SkippedUnverified, SkippedNotHtml, SkippedPageError, SkippedDisabled
    };
}

/// <summary>Page-level scan error codes stored on <c>crawl_pages.a11y_error_code</c> (not HTTP errors).</summary>
public static class A11yErrorCodes
{
    public const string Timeout = "A11Y_TIMEOUT";
    public const string InjectionFailed = "A11Y_INJECTION_FAILED";
    public const string ResultTooLarge = "A11Y_RESULT_TOO_LARGE";
    public const string ResultInvalid = "A11Y_RESULT_INVALID";
    public const string PageCrashed = "A11Y_PAGE_CRASHED";
    public const string Unexpected = "A11Y_UNEXPECTED";
}

/// <summary>Whether a finding is an automated failure or a result a person still has to check.</summary>
public static class A11yReviewType
{
    public const string Automated = "Automated";
    public const string NeedsReview = "NeedsReview";
}

/// <summary>Thrown by a browser renderer when the axe stage fails in a known way. The scanner maps it to
/// <c>crawl_pages.a11y_error_code</c> and never lets it reach the crawl job.</summary>
public sealed class AccessibilityScanException : Exception
{
    public string ErrorCode { get; }

    public AccessibilityScanException(string errorCode, string message, Exception? inner = null)
        : base(message, inner) => ErrorCode = errorCode;
}

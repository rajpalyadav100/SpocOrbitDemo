namespace SpocOrbit.Platform.Application.Verification;

/// <summary>BE-FIX-002 run lifecycle (stored as strings in <c>verification_runs</c>).</summary>
public static class VerificationRunStatus
{
    public const string Queued = "Queued";
    public const string Running = "Running";
    public const string Completed = "Completed";
    public const string Expired = "Expired";

    public static bool IsFinal(string status) => status is Completed or Expired;
}

public static class VerificationPhase
{
    public const string Queued = "Queued";
    public const string FetchingPage = "FetchingPage";
    public const string RunningRule = "RunningRule";
    public const string Comparing = "Comparing";
    public const string Completed = "Completed";
}

public static class RunOutcome
{
    public const string Passed = "Passed";
    public const string Failed = "Failed";
    public const string Inconclusive = "Inconclusive";
}

/// <summary>Why a run was Inconclusive (or Failed with a rule-specific cause). Codes only — never page content.</summary>
public static class VerificationReason
{
    public const string PageFetchFailed = "PAGE_FETCH_FAILED";
    public const string PageStatusError = "PAGE_STATUS_ERROR";
    public const string PageRedirectedOffDomain = "PAGE_REDIRECTED_OFF_DOMAIN";
    public const string BlockedBySite = "BLOCKED_BY_SITE";
    public const string Timeout = "TIMEOUT";
    public const string RenderFailed = "RENDER_FAILED";
    public const string RuleError = "RULE_ERROR";
    public const string NowNeedsReview = "NOW_NEEDS_REVIEW";
    public const string WebsiteNotAllowed = "WEBSITE_NOT_ALLOWED";
    public const string StillDetected = "STILL_DETECTED";
}

/// <summary>How a rule is re-checked. Only <see cref="PageRule"/> and <see cref="AxeRule"/> have rules today; the other
/// names are reserved so the stored value set does not change when those rules ship.</summary>
public static class VerificationStrategy
{
    public const string PageRule = "PageRule";
    public const string PageRuleWithCrawlContext = "PageRuleWithCrawlContext";
    public const string AxeRule = "AxeRule";
    public const string LinkTarget = "LinkTarget";
    public const string RedirectChain = "RedirectChain";
    public const string WebsiteRule = "WebsiteRule";
    public const string NotSupported = "NotSupported";
}

public static class ResolutionState
{
    public const string Active = "Active";
    public const string Reopened = "Reopened";
}

/// <summary>Audit actions written to <c>fix_audit_events</c> (the action CHECK in V020 lists exactly these plus V019's).</summary>
public static class VerificationAuditActions
{
    public const string VerificationRequested = "VerificationRequested";
    public const string VerificationPassed = "VerificationPassed";
    public const string VerificationFailed = "VerificationFailed";
    public const string VerificationInconclusive = "VerificationInconclusive";
    public const string ProblemResolved = "ProblemResolved";
    public const string ProblemReopened = "ProblemReopened";
    public const string ResolutionAttemptRejected = "ResolutionAttemptRejected";
}

public static class VerificationErrorCodes
{
    public const string KeyRequired = "IDEMPOTENCY.KEY_REQUIRED";
    public const string KeyReused = "IDEMPOTENCY.KEY_REUSED";
    public const string NotSupported = "FIX.VERIFICATION_NOT_SUPPORTED";
    public const string PageNotAllowed = "FIX.VERIFICATION_PAGE_NOT_ALLOWED";
}

public static class VerificationLimits
{
    public const int MaxIdempotencyKeyLength = 64;
    public const int MaxSnapshotBytes = 32 * 1024;
    public const int MaxHistoryPageSize = 100;
}

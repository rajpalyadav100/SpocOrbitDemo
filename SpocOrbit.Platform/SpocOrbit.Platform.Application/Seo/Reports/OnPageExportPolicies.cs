using SpocOrbit.Platform.Domain.Enum;
using SpocOrbit.Platform.Domain.Exceptions;

namespace SpocOrbit.Platform.Application.Seo.Reports;

/// <summary>DG-ON-014 F2.4: the allowed export status transitions (pure, shared by the service and tests). A transient failure sends an export back to Queued.</summary>
public static class OnPageExportStateMachine
{
    public static bool CanTransition(OnPageExportStatus from, OnPageExportStatus to) => (from, to) switch
    {
        (OnPageExportStatus.Queued, OnPageExportStatus.Processing) => true,
        (OnPageExportStatus.Queued, OnPageExportStatus.Cancelled) => true,
        (OnPageExportStatus.Processing, OnPageExportStatus.Finalizing) => true,
        (OnPageExportStatus.Processing, OnPageExportStatus.Queued) => true,   // transient failure, retried
        (OnPageExportStatus.Processing, OnPageExportStatus.Failed) => true,
        (OnPageExportStatus.Processing, OnPageExportStatus.Cancelled) => true,
        (OnPageExportStatus.Finalizing, OnPageExportStatus.Completed) => true,
        (OnPageExportStatus.Finalizing, OnPageExportStatus.Queued) => true,   // transient failure, retried
        (OnPageExportStatus.Finalizing, OnPageExportStatus.Failed) => true,
        (OnPageExportStatus.Finalizing, OnPageExportStatus.Cancelled) => true,
        (OnPageExportStatus.Completed, OnPageExportStatus.Archived) => true,
        (OnPageExportStatus.Failed, OnPageExportStatus.Archived) => true,
        (OnPageExportStatus.Cancelled, OnPageExportStatus.Archived) => true,
        _ => false
    };
}

/// <summary>
/// DG-ON-014 F2.10: decides whether an export failure may be retried automatically. Only environmental, short-lived problems are transient
/// (timeouts, IO, deadlocks and other transient SQL errors, browser timeouts/crashes). Domain exceptions (validation, not found, conflict, entitlement),
/// oversized or invalid output, a missing browser installation and anything unrecognised are permanent and are never retried.
/// </summary>
public static class ExportFailureClassifier
{
    // SQL Server errors that are safe to retry: timeout, deadlock victim, Azure SQL throttling / failover / transient connection errors.
    private static readonly HashSet<int> TransientSqlErrors = new() { -2, 1205, 40197, 40501, 40613, 49918, 49919, 49920, 4060, 10928, 10929, 10053, 10054, 10060 };

    public static bool IsTransient(Exception ex)
    {
        for (var e = ex; e is not null; e = e.InnerException)
        {
            if (e is DomainException) return false;
            if (e is TimeoutException or IOException or HttpRequestException) return true;
            if (e.GetType().FullName == "Microsoft.Data.SqlClient.SqlException" && SqlNumber(e) is { } number) return TransientSqlErrors.Contains(number);
            if (e.GetType().FullName == "Microsoft.Playwright.PlaywrightException") return IsTransientBrowserMessage(e.Message);
        }
        return false;
    }

    private static bool IsTransientBrowserMessage(string message) =>
        !message.Contains("Executable doesn't exist", StringComparison.OrdinalIgnoreCase)
        && (message.Contains("Timeout", StringComparison.OrdinalIgnoreCase) || message.Contains("crash", StringComparison.OrdinalIgnoreCase)
            || message.Contains("Target closed", StringComparison.OrdinalIgnoreCase) || message.Contains("has been closed", StringComparison.OrdinalIgnoreCase));

    // The Application project has no SqlClient reference, so the error number is read reflectively.
    private static int? SqlNumber(Exception e) => e.GetType().GetProperty("Number")?.GetValue(e) as int?;
}

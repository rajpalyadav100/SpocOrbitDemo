using System.Text.Json;

namespace SpocOrbit.Platform.Application.Models.Verification;

// ---- Persistence rows (Dapper) — BE-FIX-002 ----

public sealed class VerificationRunRow
{
    public Guid Id { get; set; }
    public Guid OrganizationId { get; set; }
    public Guid WebsiteId { get; set; }
    public string Source { get; set; } = string.Empty;        // "Seo" | "Accessibility"
    public Guid FindingId { get; set; }
    public string Fingerprint { get; set; } = string.Empty;
    public string RuleCode { get; set; } = string.Empty;
    public string Strategy { get; set; } = string.Empty;
    public string RuleVersion { get; set; } = string.Empty;
    public string Url { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public string Phase { get; set; } = string.Empty;
    public string? Outcome { get; set; }
    public string? Reason { get; set; }
    public string? Message { get; set; }
    public Guid RequestedByUserId { get; set; }
    public string IdempotencyKey { get; set; } = string.Empty;
    public int Attempt { get; set; }
    public int MaxAttempts { get; set; }
    public DateTimeOffset? LockedUntil { get; set; }
    public string? BeforeSnapshot { get; set; }
    public string? AfterSnapshot { get; set; }
    public string? CacheHint { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset? StartedAt { get; set; }
    public DateTimeOffset? CompletedAt { get; set; }
    public DateTimeOffset ExpiresAt { get; set; }
}

public sealed record NewVerificationRun(
    Guid OrganizationId, Guid WebsiteId, string Source, Guid FindingId, string Fingerprint, string RuleCode, string Strategy,
    string RuleVersion, string Url, Guid RequestedByUserId, string IdempotencyKey, int MaxAttempts, string BeforeSnapshotJson,
    DateTimeOffset ExpiresAt);

/// <summary>Result of the single atomic "finish a run" statement: the run is completed, the problem resolved or reopened and
/// the audit events written together or not at all.</summary>
public sealed record RunCompletion(
    Guid OrganizationId, Guid RunId, int Attempt, string Outcome, string? Reason, string? Message, string AfterSnapshotJson,
    string? CacheHint);

public enum ResolutionEffect
{
    /// <summary>The run was not in the expected state (already final, or another worker owns it): nothing changed.</summary>
    NotApplied,
    None,
    Resolved,
    Reopened
}

// ---- API DTOs ----

public sealed record VerificationRunDto(
    Guid Id,
    string Source,
    Guid FindingId,
    string RuleCode,
    string Strategy,
    string RuleVersion,
    string Status,
    string Phase,
    string? Outcome,
    string? Reason,
    string? Message,
    int Attempt,
    string? CacheHint,
    DateTimeOffset RequestedAt,
    DateTimeOffset? StartedAt,
    DateTimeOffset? CompletedAt,
    DateTimeOffset ExpiresAt,
    JsonElement? Before,
    JsonElement? After);

/// <summary>Answer to <c>POST problems/{source}/{id}/verifications</c>: 202 for a new run, 200 for a replay.</summary>
public sealed record VerificationRequestResultDto(VerificationRunDto Run, bool AlreadyRunning, bool Replayed, string StatusUrl);

public sealed record VerificationSupportDto(
    bool Supported,
    string Strategy,
    string RuleVersion,
    string? Reason,
    bool PageAllowed,
    string? PageReason,
    bool EntitlementOk,
    Guid? ActiveRunId);

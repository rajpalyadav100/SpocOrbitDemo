using SpocOrbit.Platform.Application.Models.Fixes;
using SpocOrbit.Platform.Application.Models.Verification;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Application.Ports.Out;
using SpocOrbit.Platform.Application.Verification;
using SpocOrbit.Platform.Domain.Enum;
using SpocOrbit.Platform.Domain.Exceptions;
using Microsoft.Extensions.Logging;

namespace SpocOrbit.Platform.Application.Services;

/// <summary>BE-FIX-002: the single place that resolves or reopens a problem. The effect itself is one SQL transaction in
/// <see cref="IVerificationRunRepository.CompleteAsync"/> (run → Completed, resolution row, finding status, review mark,
/// audit), so a pass can never be half-applied; this class decides what to record and reports the result.</summary>
public sealed class ProblemResolutionService : IProblemResolutionService
{
    private readonly IVerificationRunRepository _runs;
    private readonly IProblemRepository _problems;
    private readonly IFixCenterRepository _audit;
    private readonly ILogger<ProblemResolutionService> _logger;

    public ProblemResolutionService(IVerificationRunRepository runs, IProblemRepository problems, IFixCenterRepository audit,
        ILogger<ProblemResolutionService> logger)
    {
        _runs = runs;
        _problems = problems;
        _audit = audit;
        _logger = logger;
    }

    public async Task<ResolutionEffect> ApplyRunResultAsync(VerificationRunRow run, string outcome, string? reason, string? message,
        string afterSnapshotJson, string? cacheHint, CancellationToken ct = default)
    {
        var effect = await _runs.CompleteAsync(
            new RunCompletion(run.OrganizationId, run.Id, run.Attempt, outcome, reason, message, afterSnapshotJson, cacheHint), ct);

        if (effect == ResolutionEffect.NotApplied)
        {
            _logger.LogInformation("Verification {RunId} result ignored: the run is no longer in the expected state", run.Id);
            return effect;
        }

        var durationMs = (long)Math.Max(0, (DateTimeOffset.UtcNow - (run.StartedAt ?? run.CreatedAt)).TotalMilliseconds);
        VerificationMetrics.RecordCompleted(run.Strategy, outcome, reason, durationMs);
        if (effect == ResolutionEffect.Resolved) VerificationMetrics.RecordResolved(run.Strategy);
        if (effect == ResolutionEffect.Reopened) VerificationMetrics.RecordReopened(reason ?? VerificationReason.StillDetected);

        _logger.LogInformation("Verification {RunId} ({Strategy}) finished: {Outcome} {Reason}, effect {Effect}",
            run.Id, run.Strategy, outcome, reason ?? "-", effect);
        return effect;
    }

    public async Task RejectDirectResolveAsync(Guid organizationId, Guid userId, ProblemSource source, Guid findingId,
        CancellationToken ct = default)
    {
        var finding = await _problems.GetDetailAsync(organizationId, source, findingId, ct)
            ?? throw new NotFoundException("Problem", findingId);

        await _audit.AddAuditEventAsync(new NewFixAuditEvent(organizationId, finding.WebsiteId, finding.Fingerprint, findingId, null,
            VerificationAuditActions.ResolutionAttemptRejected, userId, "{\"requestedStatus\":\"Resolved\"}", null, null), ct);

        VerificationMetrics.RecordRejected();
        throw new VerificationRequiredException(
            $"{VerificationRequiredException.ErrorCode}: a problem can only become Resolved after a passed verification.",
            $"/api/v1/problems/{source}/{findingId}/verifications");
    }
}

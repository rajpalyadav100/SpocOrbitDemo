using System.Text.Json;
using SpocOrbit.Platform.Application.Models.Verification;

namespace SpocOrbit.Platform.Application.Verification;

/// <summary>BE-FIX-002: run row → API DTO. Snapshots are stored as JSON text and returned as JSON objects.</summary>
public static class VerificationMapper
{
    public static VerificationRunDto ToDto(VerificationRunRow r) => new(
        r.Id, r.Source, r.FindingId, r.RuleCode, r.Strategy, r.RuleVersion, r.Status, r.Phase, r.Outcome, r.Reason, r.Message,
        r.Attempt, r.CacheHint, r.CreatedAt, r.StartedAt, r.CompletedAt, r.ExpiresAt, Parse(r.BeforeSnapshot), Parse(r.AfterSnapshot));

    public static string StatusUrl(Guid runId) => $"/api/v1/verifications/{runId}";

    private static JsonElement? Parse(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return null;
        try
        {
            using var doc = JsonDocument.Parse(json);
            return doc.RootElement.Clone();
        }
        catch (JsonException)
        {
            return null;
        }
    }
}

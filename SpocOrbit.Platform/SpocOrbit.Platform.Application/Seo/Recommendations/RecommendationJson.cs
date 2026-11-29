using System.Text.Json;
using SpocOrbit.Platform.Application.Models.Recommendations;
using SpocOrbit.Platform.Domain.Enum;

namespace SpocOrbit.Platform.Application.Seo.Recommendations;

/// <summary>BE-ON-011: JSON helpers for the stored tags / finding ids / version content, plus the per-feature AI credit cost. Pure.</summary>
public static class RecommendationJson
{
    public static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web);

    public static string Serialize<T>(T value) => JsonSerializer.Serialize(value, Options);

    public static IReadOnlyList<string> Tags(string? json) => ReadList<string>(json);

    public static IReadOnlyList<Guid> Guids(string? json) => ReadList<Guid>(json);

    public static IReadOnlyList<string> StringList(string? json) => ReadList<string>(json);

    public static RecommendationContent? Content(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return null;
        try { return JsonSerializer.Deserialize<RecommendationContent>(json, Options); }
        catch (JsonException) { return null; }
    }

    public static StoredAiSuggestion? Stored(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return null;
        try { return JsonSerializer.Deserialize<StoredAiSuggestion>(json, Options); }
        catch (JsonException) { return null; }
    }

    /// <summary>The snapshot saved in a version row for the given record state.</summary>
    public static RecommendationContent ToContent(RecommendationRow row) =>
        new(row.Title, row.Description, row.SuggestedAction, row.Details, row.RecommendationType, row.Priority, Tags(row.TagsJson), Stored(row.AiSuggestionJson));

    private static IReadOnlyList<T> ReadList<T>(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return Array.Empty<T>();
        try { return JsonSerializer.Deserialize<List<T>>(json, Options) ?? new List<T>(); }
        catch (JsonException) { return Array.Empty<T>(); }
    }
}

/// <summary>BE-ON-011.9: credits charged per successful generation (the unit stored in usage counters). The monthly allowance itself lives in plan_features.</summary>
public static class AiCreditCosts
{
    public static int For(AiGenerationType type) => type switch
    {
        AiGenerationType.ContentBrief => 20,
        AiGenerationType.FaqIdeas => 15,
        AiGenerationType.CustomPrompt => 15,
        AiGenerationType.Explain => 5,
        _ => 10
    };
}

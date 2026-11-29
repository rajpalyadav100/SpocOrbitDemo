namespace SpocOrbit.Platform.Application.Configuration;

/// <summary>
/// BE-ON-011: non-secret limits for AI-assisted recommendations (section "RecommendationAi"). Every value has a safe default so no configuration is
/// required. The provider endpoint, key and model are reused from <see cref="SeoAiOptions"/> (the existing OpenAI-compatible provider configuration);
/// no credential is ever stored in recommendation settings.
/// </summary>
public sealed class RecommendationAiOptions
{
    public const string SectionName = "RecommendationAi";

    /// <summary>Extra model names users may select besides the default <see cref="SeoAiOptions.Model"/>.</summary>
    public string[] AllowedModels { get; set; } = Array.Empty<string>();

    /// <summary>Per-call timeout for the provider request.</summary>
    public int TimeoutSeconds { get; set; } = 30;

    /// <summary>Maximum characters of untrusted page text placed in a prompt.</summary>
    public int MaxPageTextChars { get; set; } = 2000;

    /// <summary>Maximum characters of user-supplied context / custom prompt placed in a prompt.</summary>
    public int MaxUserTextChars { get; set; } = 4000;

    /// <summary>Maximum characters accepted from the provider; longer output is rejected.</summary>
    public int MaxOutputChars { get; set; } = 12000;

    /// <summary>Highest temperature a user may select (provider-supported range is 0..1).</summary>
    public double MaxTemperature { get; set; } = 1.0;
}

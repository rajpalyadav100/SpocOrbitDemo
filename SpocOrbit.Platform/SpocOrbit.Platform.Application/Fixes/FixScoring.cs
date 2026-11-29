namespace SpocOrbit.Platform.Application.Fixes;

/// <summary>Deterministic 0-100 confidence (BE-FIX-001 section 4). Every applied factor is returned so a person can
/// see why a fix has the score it has.</summary>
public static class ConfidenceCalculator
{
    public static ConfidenceResult Compute(IFixTemplate template, FixDraft draft, FixContext context)
    {
        var factors = new List<ConfidenceFactorDto>
        {
            new(ConfidenceFactorCodes.TemplateBase, template.BaseConfidence, "Typical confidence for this kind of fix.")
        };
        var score = template.BaseConfidence;

        void Adjust(string code, int effect, string text)
        {
            score += effect;
            factors.Add(new ConfidenceFactorDto(code, effect, text));
        }

        // Caps only show up as a factor when they actually lower the score.
        void Cap(string code, int cap, string text)
        {
            if (score <= cap) return;
            var effect = cap - score;
            score = cap;
            factors.Add(new ConfidenceFactorDto(code, effect, text));
        }

        if (draft.EvidenceMissing)
        {
            draft.FixType = FixTypes.GuidanceOnly;
        }
        else if (draft.EvidencePartial)
        {
            Adjust(ConfidenceFactorCodes.EvidencePartial, -20, "Some of the evidence was cut off or couldn't be read.");
        }
        else
        {
            Adjust(ConfidenceFactorCodes.EvidenceComplete, 10, "We found everything the template needs in the evidence.");
        }

        if (draft.ValueDerived)
            Adjust(ConfidenceFactorCodes.ValueDerived, 10, "The inserted value comes from facts we measured, not a guess.");

        if (!context.IsCurrent || context.ChangeStatus == "NotRechecked")
            Adjust(ConfidenceFactorCodes.NotCurrent, -10, "This problem wasn't found in the latest scan.");

        if (draft.EvidenceMissing)
            Cap(ConfidenceFactorCodes.EvidenceMissing, 30, "There was no usable evidence, so only guidance is shown.");
        if (draft.UnsafeEvidence)
            Cap(ConfidenceFactorCodes.UnsafeContentInEvidence, 30, "Part of the evidence looked unsafe to reproduce.");
        if (context.ReviewType == "NeedsReview")
            Cap(ConfidenceFactorCodes.NeedsReviewFinding, 40, "The scanner couldn't decide this on its own.");
        if (draft.MayBeIntentional)
            Cap(ConfidenceFactorCodes.MayBeIntentional, 49, "This setting may be deliberate.");
        if (draft.HasPlaceholders)
            Cap(ConfidenceFactorCodes.HumanContentNeeded, 60, "A person needs to write part of this fix, so confidence is capped at 60.");

        score = Math.Clamp(score, 0, 100);
        return new ConfidenceResult(score, ConfidenceBands.For(score), factors);
    }
}

/// <summary>Decides whether a person must look at a fix before it is used (BE-FIX-001 section 5).</summary>
public static class ReviewClassifier
{
    private static readonly Dictionary<string, string> Text = new(StringComparer.Ordinal)
    {
        [ReviewReasonCodes.LowConfidence] = "We aren't confident enough in this suggestion.",
        [ReviewReasonCodes.HumanContentNeeded] = "Only a person can write the wording this fix needs.",
        [ReviewReasonCodes.MayBeIntentional] = "This setting may be deliberate on your site.",
        [ReviewReasonCodes.AxeNeedsReview] = "The scanner couldn't decide this on its own.",
        [ReviewReasonCodes.UnsafeEvidence] = "Part of this element looked unsafe to reproduce, so we didn't generate code for it.",
        [ReviewReasonCodes.MediumConfidence] = "This suggestion is likely right but isn't certain.",
        [ReviewReasonCodes.ServerConfig] = "Server and hosting settings differ from site to site.",
        [ReviewReasonCodes.AssumedValue] = "A value was assumed because it couldn't be detected."
    };

    public static ReviewResult Classify(string band, FixDraft draft, FixContext context)
    {
        var required = new List<string>();
        if (band == ConfidenceBands.Low) required.Add(ReviewReasonCodes.LowConfidence);
        if (draft.HasPlaceholders) required.Add(ReviewReasonCodes.HumanContentNeeded);
        if (draft.MayBeIntentional) required.Add(ReviewReasonCodes.MayBeIntentional);
        if (context.ReviewType == "NeedsReview") required.Add(ReviewReasonCodes.AxeNeedsReview);
        if (draft.UnsafeEvidence) required.Add(ReviewReasonCodes.UnsafeEvidence);
        if (required.Count > 0) return new ReviewResult(ReviewRequirements.Required, ToReasons(required));

        var recommended = new List<string>();
        if (band == ConfidenceBands.Medium) recommended.Add(ReviewReasonCodes.MediumConfidence);
        if (draft.FixType == FixTypes.ConfigChange || draft.ServerConfig) recommended.Add(ReviewReasonCodes.ServerConfig);
        if (draft.AssumedValue) recommended.Add(ReviewReasonCodes.AssumedValue);
        if (recommended.Count > 0) return new ReviewResult(ReviewRequirements.Recommended, ToReasons(recommended));

        return new ReviewResult(ReviewRequirements.None, Array.Empty<ReviewReasonDto>());
    }

    /// <summary>Derived, never stored: a Low-confidence fix can never come out as <c>ReadyToUse</c>.</summary>
    public static string Presentation(string band, string requirement)
    {
        if (band == ConfidenceBands.Low || requirement == ReviewRequirements.Required) return FixPresentations.ManualReviewRequired;
        if (band == ConfidenceBands.Medium || requirement == ReviewRequirements.Recommended) return FixPresentations.ReviewBeforeUse;
        return FixPresentations.ReadyToUse;
    }

    /// <summary>Server-owned warning text shown next to a fix that needs review.</summary>
    public static string? Warning(string requirement, IReadOnlyList<ReviewReasonDto> reasons) => requirement switch
    {
        ReviewRequirements.Required => "A person needs to review this before it's used. " + string.Join(" ", reasons.Select(r => r.Text)),
        ReviewRequirements.Recommended => "Check this fits your site before using it.",
        _ => null
    };

    private static IReadOnlyList<ReviewReasonDto> ToReasons(IEnumerable<string> codes) =>
        codes.Select(c => new ReviewReasonDto(c, Text[c])).ToList();
}

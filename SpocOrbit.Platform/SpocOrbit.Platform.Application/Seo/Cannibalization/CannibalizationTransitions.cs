using SpocOrbit.Platform.Domain.Enum;

namespace SpocOrbit.Platform.Application.Seo.Cannibalization;

/// <summary>BE-ON-010.5: the allowed review-status transitions of a cannibalization candidate. Pure.</summary>
public static class CannibalizationTransitions
{
    private static readonly IReadOnlyDictionary<CannibalizationStatus, CannibalizationStatus[]> Allowed =
        new Dictionary<CannibalizationStatus, CannibalizationStatus[]>
        {
            [CannibalizationStatus.Open] = new[] { CannibalizationStatus.InReview, CannibalizationStatus.Accepted, CannibalizationStatus.Dismissed },
            [CannibalizationStatus.InReview] = new[] { CannibalizationStatus.Open, CannibalizationStatus.Accepted, CannibalizationStatus.Dismissed },
            [CannibalizationStatus.Accepted] = new[] { CannibalizationStatus.InReview, CannibalizationStatus.Dismissed, CannibalizationStatus.Resolved },
            [CannibalizationStatus.Dismissed] = new[] { CannibalizationStatus.Open },
            [CannibalizationStatus.Resolved] = new[] { CannibalizationStatus.Open }
        };

    public static bool IsAllowed(CannibalizationStatus from, CannibalizationStatus to) => Allowed[from].Contains(to);
}

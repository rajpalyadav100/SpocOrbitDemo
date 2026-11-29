using SpocOrbit.Platform.Domain.Enum;

namespace SpocOrbit.Platform.Application.Seo.Recommendations;

/// <summary>BE-ON-011.2: the allowed status transitions of a recommendation (validated on the server for single and bulk actions). Pure.</summary>
public static class RecommendationTransitions
{
    private static readonly IReadOnlyDictionary<RecommendationStatus, RecommendationStatus[]> Allowed =
        new Dictionary<RecommendationStatus, RecommendationStatus[]>
        {
            [RecommendationStatus.Pending] = new[] { RecommendationStatus.InReview, RecommendationStatus.Approved, RecommendationStatus.Dismissed },
            [RecommendationStatus.InReview] = new[] { RecommendationStatus.Pending, RecommendationStatus.Approved, RecommendationStatus.Dismissed },
            [RecommendationStatus.Approved] = new[] { RecommendationStatus.InReview, RecommendationStatus.Completed },
            [RecommendationStatus.Dismissed] = new[] { RecommendationStatus.Pending },
            [RecommendationStatus.Completed] = Array.Empty<RecommendationStatus>()
        };

    public static bool IsAllowed(RecommendationStatus from, RecommendationStatus to) => Allowed[from].Contains(to);

    /// <summary>Statuses a bulk "change status" may target (Approved/Dismissed have their own explicit actions).</summary>
    public static bool IsBulkStatusTarget(RecommendationStatus status) =>
        status is RecommendationStatus.Pending or RecommendationStatus.InReview or RecommendationStatus.Completed;
}

using FluentValidation;

namespace SpocOrbit.Platform.Application.Queries.ListAuditSnapshotRecommendations;

public class ListAuditSnapshotRecommendationsRequestValidator : AbstractValidator<ListAuditSnapshotRecommendationsRequest>
{
    public ListAuditSnapshotRecommendationsRequestValidator()
    {
        RuleFor(x => x.WebsiteId).NotEmpty();
        RuleFor(x => x.SnapshotId).NotEmpty();
        RuleFor(x => x.Page).GreaterThanOrEqualTo(1);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 100);
    }
}

using FluentValidation;
using SpocOrbit.Platform.Application.AuditHistory;

namespace SpocOrbit.Platform.Application.Queries.ListAuditSnapshotPages;

public class ListAuditSnapshotPagesRequestValidator : AbstractValidator<ListAuditSnapshotPagesRequest>
{
    public ListAuditSnapshotPagesRequestValidator()
    {
        RuleFor(x => x.WebsiteId).NotEmpty();
        RuleFor(x => x.SnapshotId).NotEmpty();
        RuleFor(x => x.Page).GreaterThanOrEqualTo(1);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 100);
        RuleFor(x => x.Search).MaximumLength(AuditHistoryValidation.MaxSearchLength);
    }
}

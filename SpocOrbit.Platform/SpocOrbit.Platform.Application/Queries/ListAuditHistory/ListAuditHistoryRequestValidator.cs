using FluentValidation;
using SpocOrbit.Platform.Application.AuditHistory;
using SpocOrbit.Platform.Application.Models.AuditHistory;

namespace SpocOrbit.Platform.Application.Queries.ListAuditHistory;

public class ListAuditHistoryRequestValidator : AbstractValidator<ListAuditHistoryRequest>
{
    public ListAuditHistoryRequestValidator()
    {
        RuleFor(x => x.WebsiteId).NotEmpty();
        RuleFor(x => x.Page).GreaterThanOrEqualTo(1);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 100);
        RuleFor(x => x.Search).MaximumLength(AuditHistoryValidation.MaxSearchLength);
        RuleFor(x => x.Status).Must(v => AuditHistoryValidation.IsAllOrOneOf(v, AuditHistoryRules.AuditStatuses));
        RuleFor(x => x.Type).Must(v => AuditHistoryValidation.IsAllOrOneOf(v, AuditHistoryRules.SnapshotTypes));
        RuleFor(x => x.SortBy).Must(v => AuditHistoryValidation.IsEmptyOrOneOf(v, AuditHistoryRules.SnapshotSortFields));
        RuleFor(x => x.SortDirection).Must(AuditHistoryValidation.IsSortDirection);
        RuleFor(x => x).Must(x => x.From is null || x.To is null || x.From < x.To)
            .WithMessage("'From' must be before 'To'.");
    }
}

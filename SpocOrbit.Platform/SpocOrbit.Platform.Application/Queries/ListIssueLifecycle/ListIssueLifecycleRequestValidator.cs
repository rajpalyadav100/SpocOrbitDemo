using FluentValidation;
using SpocOrbit.Platform.Application.AuditHistory;
using SpocOrbit.Platform.Application.Models.AuditHistory;

namespace SpocOrbit.Platform.Application.Queries.ListIssueLifecycle;

public class ListIssueLifecycleRequestValidator : AbstractValidator<ListIssueLifecycleRequest>
{
    public ListIssueLifecycleRequestValidator()
    {
        RuleFor(x => x.WebsiteId).NotEmpty();
        RuleFor(x => x.Page).GreaterThanOrEqualTo(1);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 100);
        RuleFor(x => x.Search).MaximumLength(AuditHistoryValidation.MaxSearchLength);
        RuleFor(x => x.Classification).Must(v => AuditHistoryValidation.IsAllOrOneOf(v, AuditHistoryRules.Classifications));
        RuleFor(x => x.ReviewStatus).Must(v => AuditHistoryValidation.IsAllOrOneOf(v, AuditHistoryRules.ReviewStatuses));
        // Design gap 6
        RuleFor(x => x.Severity).Must(v => AuditHistoryValidation.IsAllOrOneOf(v, AuditHistoryRules.Severities));
        RuleFor(x => x.Category).Must(v => AuditHistoryValidation.IsAllOrOneOf(v, AuditHistoryRules.Categories));
        RuleFor(x => x.SortBy).Must(v => string.IsNullOrWhiteSpace(v) || AuditHistoryRules.LifecycleSortFields.Contains(v, StringComparer.OrdinalIgnoreCase));
        RuleFor(x => x.SortDirection).Must(AuditHistoryValidation.IsSortDirection);
        RuleFor(x => x).Must(x => AuditHistoryValidation.IsValidRange(x.From, x.To)).WithName("to")
            .WithMessage($"'to' must be after 'from' and the range at most {AuditHistoryValidation.MaxRangeDays} days.");
    }
}

using FluentValidation;
using SpocOrbit.Platform.Application.AuditHistory;
using SpocOrbit.Platform.Application.Models.AuditHistory;

namespace SpocOrbit.Platform.Application.Queries.GetAuditComparison;

public class GetAuditComparisonRequestValidator : AbstractValidator<GetAuditComparisonRequest>
{
    public GetAuditComparisonRequestValidator()
    {
        RuleFor(x => x.WebsiteId).NotEmpty();
        RuleFor(x => x.ComparisonId).NotEmpty();
        RuleFor(x => x.Classification).Must(v => AuditHistoryValidation.IsAllOrOneOf(v, AuditHistoryRules.Classifications));
    }
}

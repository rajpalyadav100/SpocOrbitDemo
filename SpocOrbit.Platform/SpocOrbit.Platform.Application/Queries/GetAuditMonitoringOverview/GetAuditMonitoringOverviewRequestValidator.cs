using FluentValidation;
using SpocOrbit.Platform.Application.AuditHistory;

namespace SpocOrbit.Platform.Application.Queries.GetAuditMonitoringOverview;

public class GetAuditMonitoringOverviewRequestValidator : AbstractValidator<GetAuditMonitoringOverviewRequest>
{
    public GetAuditMonitoringOverviewRequestValidator()
    {
        RuleFor(x => x.WebsiteId).NotEmpty();
        RuleFor(x => x).Must(x => AuditHistoryValidation.IsValidRange(x.From, x.To))
            .WithMessage($"'From' must be before 'To' and the range at most {AuditHistoryValidation.MaxRangeDays} days.");
    }
}

using FluentValidation;
using SpocOrbit.Platform.Application.Models.Performance;

namespace SpocOrbit.Platform.Application.Queries.GetPerformanceAudit;

public class GetPerformanceAuditRequestValidator : AbstractValidator<GetPerformanceAuditRequest>
{
    public GetPerformanceAuditRequestValidator()
    {
        RuleFor(x => x.WebsiteId).NotEmpty();
        RuleFor(x => x.AuditId).NotEmpty();
    }
}

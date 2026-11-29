using FluentValidation;
using SpocOrbit.Platform.Application.Models.Performance;

namespace SpocOrbit.Platform.Application.Commands.StartPerformanceAudit;

public class StartPerformanceAuditRequestValidator : AbstractValidator<StartPerformanceAuditRequest>
{
    public StartPerformanceAuditRequestValidator()
    {
        RuleFor(x => x.WebsiteId).NotEmpty();
        RuleFor(x => x.PageIds).Must(ids => ids is null || ids.Count <= 200).WithMessage("Select at most 200 pages.");
        RuleForEach(x => x.PageIds).NotEmpty();
        RuleFor(x => x.Device).Must(d => PerformanceValidation.IsAllOrOneOf(d, PerformanceValidation.AuditDevices)).WithMessage("Device must be Mobile, Desktop or Both.");
        RuleForEach(x => x.Devices).Must(d => PerformanceValidation.IsEmptyOrOneOf(d, PerformanceValidation.AuditDevices)).WithMessage("Devices must be Mobile or Desktop.");
    }
}

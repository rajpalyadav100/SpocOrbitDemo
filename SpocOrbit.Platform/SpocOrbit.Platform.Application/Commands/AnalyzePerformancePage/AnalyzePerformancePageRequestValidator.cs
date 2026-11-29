using FluentValidation;
using SpocOrbit.Platform.Application.Models.Performance;

namespace SpocOrbit.Platform.Application.Commands.AnalyzePerformancePage;

public class AnalyzePerformancePageRequestValidator : AbstractValidator<AnalyzePerformancePageRequest>
{
    public AnalyzePerformancePageRequestValidator()
    {
        RuleFor(x => x.WebsiteId).NotEmpty();
        RuleFor(x => x.PageId).NotEmpty();
        RuleForEach(x => x.Devices).Must(d => PerformanceValidation.IsEmptyOrOneOf(d, PerformanceValidation.AuditDevices)).WithMessage("Devices must be Mobile or Desktop.");
    }
}

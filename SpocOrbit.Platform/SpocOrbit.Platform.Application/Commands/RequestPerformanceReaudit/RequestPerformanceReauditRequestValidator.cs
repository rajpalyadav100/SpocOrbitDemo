using FluentValidation;
using SpocOrbit.Platform.Application.Models.Performance;

namespace SpocOrbit.Platform.Application.Commands.RequestPerformanceReaudit;

public class RequestPerformanceReauditRequestValidator : AbstractValidator<RequestPerformanceReauditRequest>
{
    public RequestPerformanceReauditRequestValidator()
    {
        RuleFor(x => x.WebsiteId).NotEmpty();
        RuleFor(x => x.PageId).NotEmpty();
    }
}

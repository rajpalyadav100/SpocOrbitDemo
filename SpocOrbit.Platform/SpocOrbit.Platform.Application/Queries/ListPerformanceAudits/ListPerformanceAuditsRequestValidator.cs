using FluentValidation;

namespace SpocOrbit.Platform.Application.Queries.ListPerformanceAudits;

public class ListPerformanceAuditsRequestValidator : AbstractValidator<ListPerformanceAuditsRequest>
{
    public ListPerformanceAuditsRequestValidator()
    {
        RuleFor(x => x.WebsiteId).NotEmpty();
    }
}

using FluentValidation;
using SpocOrbit.Platform.Application.Models.Performance;

namespace SpocOrbit.Platform.Application.Queries.GetPerformancePageImprovementHistory;

public class GetPerformancePageImprovementHistoryRequestValidator : AbstractValidator<GetPerformancePageImprovementHistoryRequest>
{
    public GetPerformancePageImprovementHistoryRequestValidator()
    {
        RuleFor(x => x.WebsiteId).NotEmpty();
        RuleFor(x => x.PageId).NotEmpty();
    }
}

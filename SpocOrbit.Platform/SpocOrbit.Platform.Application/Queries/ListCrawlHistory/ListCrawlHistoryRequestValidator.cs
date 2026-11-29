using FluentValidation;

namespace SpocOrbit.Platform.Application.Queries.ListCrawlHistory;

public class ListCrawlHistoryRequestValidator : AbstractValidator<ListCrawlHistoryRequest>
{
    public ListCrawlHistoryRequestValidator()
    {
        RuleFor(x => x.Page).GreaterThanOrEqualTo(1);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 100);
    }
}

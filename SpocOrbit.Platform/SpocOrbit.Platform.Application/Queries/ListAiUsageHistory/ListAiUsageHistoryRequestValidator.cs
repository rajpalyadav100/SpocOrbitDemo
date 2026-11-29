using FluentValidation;

namespace SpocOrbit.Platform.Application.Queries.ListAiUsageHistory;

public class ListAiUsageHistoryRequestValidator : AbstractValidator<ListAiUsageHistoryRequest>
{
    public ListAiUsageHistoryRequestValidator()
    {
        RuleFor(x => x.WebsiteId).NotEmpty();
        RuleFor(x => x.PageNumber).GreaterThanOrEqualTo(1);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 100);
        RuleFor(x => x).Must(x => !x.DateFrom.HasValue || !x.DateTo.HasValue || x.DateFrom <= x.DateTo).WithMessage("DateFrom must not be after DateTo.");
    }
}

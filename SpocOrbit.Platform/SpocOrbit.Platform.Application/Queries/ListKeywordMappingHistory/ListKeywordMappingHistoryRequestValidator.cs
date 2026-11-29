using FluentValidation;

namespace SpocOrbit.Platform.Application.Queries.ListKeywordMappingHistory;

public class ListKeywordMappingHistoryRequestValidator : AbstractValidator<ListKeywordMappingHistoryRequest>
{
    public ListKeywordMappingHistoryRequestValidator()
    {
        RuleFor(x => x.WebsiteId).NotEmpty();
        RuleFor(x => x.PageUrl).MaximumLength(2048);
        RuleFor(x => x.Page).GreaterThanOrEqualTo(1);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 100);
    }
}

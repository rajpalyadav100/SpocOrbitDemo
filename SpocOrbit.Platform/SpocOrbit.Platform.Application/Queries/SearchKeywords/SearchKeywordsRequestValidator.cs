using FluentValidation;

namespace SpocOrbit.Platform.Application.Queries.SearchKeywords;

public class SearchKeywordsRequestValidator : AbstractValidator<SearchKeywordsRequest>
{
    public SearchKeywordsRequestValidator()
    {
        RuleFor(x => x.WebsiteId).NotEmpty();
        RuleFor(x => x.Query).MaximumLength(200);
    }
}

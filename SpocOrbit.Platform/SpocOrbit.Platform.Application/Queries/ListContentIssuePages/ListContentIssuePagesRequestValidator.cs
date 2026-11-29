using FluentValidation;

namespace SpocOrbit.Platform.Application.Queries.ListContentIssuePages;

public class ListContentIssuePagesRequestValidator : AbstractValidator<ListContentIssuePagesRequest>
{
    public ListContentIssuePagesRequestValidator()
    {
        RuleFor(x => x.WebsiteId).NotEmpty();
        RuleFor(x => x.AuditId).NotEmpty();
        RuleFor(x => x.IssueId).NotEmpty();
        RuleFor(x => x.Page).GreaterThanOrEqualTo(1);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 100);
        RuleFor(x => x.Search).MaximumLength(200);
    }
}

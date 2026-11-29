using FluentValidation;

namespace SpocOrbit.Platform.Application.Queries.ListContentIssueHistory;

public class ListContentIssueHistoryRequestValidator : AbstractValidator<ListContentIssueHistoryRequest>
{
    public ListContentIssueHistoryRequestValidator()
    {
        RuleFor(x => x.WebsiteId).NotEmpty();
        RuleFor(x => x.AuditId).NotEmpty();
        RuleFor(x => x.IssueId).NotEmpty();
    }
}

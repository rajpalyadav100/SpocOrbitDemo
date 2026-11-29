using FluentValidation;

namespace SpocOrbit.Platform.Application.Queries.GetContentIssue;

public class GetContentIssueRequestValidator : AbstractValidator<GetContentIssueRequest>
{
    public GetContentIssueRequestValidator()
    {
        RuleFor(x => x.WebsiteId).NotEmpty();
        RuleFor(x => x.AuditId).NotEmpty();
        RuleFor(x => x.IssueId).NotEmpty();
    }
}

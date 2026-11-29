using FluentValidation;

namespace SpocOrbit.Platform.Application.Queries.GetLinksImagesIssue;

public class GetLinksImagesIssueRequestValidator : AbstractValidator<GetLinksImagesIssueRequest>
{
    public GetLinksImagesIssueRequestValidator()
    {
        RuleFor(x => x.WebsiteId).NotEmpty();
        RuleFor(x => x.AuditId).NotEmpty();
        RuleFor(x => x.IssueId).NotEmpty();
    }
}

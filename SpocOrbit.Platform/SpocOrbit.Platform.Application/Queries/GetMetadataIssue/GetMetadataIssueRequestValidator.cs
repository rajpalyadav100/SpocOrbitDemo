using FluentValidation;

namespace SpocOrbit.Platform.Application.Queries.GetMetadataIssue;

public class GetMetadataIssueRequestValidator : AbstractValidator<GetMetadataIssueRequest>
{
    public GetMetadataIssueRequestValidator()
    {
        RuleFor(x => x.WebsiteId).NotEmpty();
        RuleFor(x => x.AuditId).NotEmpty();
        RuleFor(x => x.IssueId).NotEmpty();
    }
}

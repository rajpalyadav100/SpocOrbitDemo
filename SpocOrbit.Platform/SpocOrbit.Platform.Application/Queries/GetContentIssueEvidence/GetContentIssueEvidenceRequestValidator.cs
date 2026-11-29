using FluentValidation;

namespace SpocOrbit.Platform.Application.Queries.GetContentIssueEvidence;

public class GetContentIssueEvidenceRequestValidator : AbstractValidator<GetContentIssueEvidenceRequest>
{
    public GetContentIssueEvidenceRequestValidator()
    {
        RuleFor(x => x.WebsiteId).NotEmpty();
        RuleFor(x => x.AuditId).NotEmpty();
        RuleFor(x => x.IssueId).NotEmpty();
    }
}

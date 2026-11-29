using FluentValidation;
using SpocOrbit.Platform.Application.Models.StructuredData;

namespace SpocOrbit.Platform.Application.Queries.GetStructuredDataIssue;

public class GetStructuredDataIssueRequestValidator : AbstractValidator<GetStructuredDataIssueRequest>
{
    public GetStructuredDataIssueRequestValidator()
    {
        RuleFor(x => x.WebsiteId).NotEmpty();
        RuleFor(x => x.AuditId).NotEmpty();
        RuleFor(x => x.IssueId).NotEmpty();
    }
}

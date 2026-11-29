using FluentValidation;

namespace SpocOrbit.Platform.Application.Queries.GetContentSummary;

public class GetContentSummaryRequestValidator : AbstractValidator<GetContentSummaryRequest>
{
    public GetContentSummaryRequestValidator()
    {
        RuleFor(x => x.WebsiteId).NotEmpty();
        RuleFor(x => x.AuditId).NotEmpty();
    }
}

using FluentValidation;

namespace SpocOrbit.Platform.Application.Queries.GetLinksImagesSummary;

public class GetLinksImagesSummaryRequestValidator : AbstractValidator<GetLinksImagesSummaryRequest>
{
    public GetLinksImagesSummaryRequestValidator()
    {
        RuleFor(x => x.WebsiteId).NotEmpty();
        RuleFor(x => x.AuditId).NotEmpty();
    }
}

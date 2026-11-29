using FluentValidation;

namespace SpocOrbit.Platform.Application.Queries.GetKeywordMappingSummary;

public class GetKeywordMappingSummaryRequestValidator : AbstractValidator<GetKeywordMappingSummaryRequest>
{
    public GetKeywordMappingSummaryRequestValidator()
    {
        RuleFor(x => x.WebsiteId).NotEmpty();
        RuleFor(x => x.AuditId).NotEmpty().When(x => x.AuditId.HasValue);
    }
}

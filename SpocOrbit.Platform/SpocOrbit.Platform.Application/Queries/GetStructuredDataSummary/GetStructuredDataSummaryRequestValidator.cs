using FluentValidation;
using SpocOrbit.Platform.Application.Models.StructuredData;

namespace SpocOrbit.Platform.Application.Queries.GetStructuredDataSummary;

public class GetStructuredDataSummaryRequestValidator : AbstractValidator<GetStructuredDataSummaryRequest>
{
    public GetStructuredDataSummaryRequestValidator()
    {
        RuleFor(x => x.WebsiteId).NotEmpty();
        RuleFor(x => x.AuditId).NotEmpty();
    }
}

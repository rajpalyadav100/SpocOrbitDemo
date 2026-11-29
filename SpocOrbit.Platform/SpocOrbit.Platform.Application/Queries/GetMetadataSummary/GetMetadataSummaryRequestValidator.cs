using FluentValidation;

namespace SpocOrbit.Platform.Application.Queries.GetMetadataSummary;

public class GetMetadataSummaryRequestValidator : AbstractValidator<GetMetadataSummaryRequest>
{
    public GetMetadataSummaryRequestValidator()
    {
        RuleFor(x => x.WebsiteId).NotEmpty();
        RuleFor(x => x.AuditId).NotEmpty();
    }
}

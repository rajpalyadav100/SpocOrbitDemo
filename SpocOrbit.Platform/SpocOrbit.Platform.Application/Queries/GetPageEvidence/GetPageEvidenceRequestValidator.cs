using FluentValidation;

namespace SpocOrbit.Platform.Application.Queries.GetPageEvidence;

public class GetPageEvidenceRequestValidator : AbstractValidator<GetPageEvidenceRequest>
{
    public GetPageEvidenceRequestValidator()
    {
        RuleFor(x => x.WebsiteId).NotEmpty();
        RuleFor(x => x.PageUrl).NotEmpty().MaximumLength(2048);
        RuleFor(x => x.AuditId).NotEmpty().When(x => x.AuditId.HasValue);
    }
}

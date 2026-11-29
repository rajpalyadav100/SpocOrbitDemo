using FluentValidation;

namespace SpocOrbit.Platform.Application.Queries.GetCannibalizationEvidence;

public class GetCannibalizationEvidenceRequestValidator : AbstractValidator<GetCannibalizationEvidenceRequest>
{
    public GetCannibalizationEvidenceRequestValidator()
    {
        RuleFor(x => x.WebsiteId).NotEmpty();
        RuleFor(x => x.CandidateId).NotEmpty();
    }
}

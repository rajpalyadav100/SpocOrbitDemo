using FluentValidation;

namespace SpocOrbit.Platform.Application.Queries.GetCannibalizationCandidate;

public class GetCannibalizationCandidateRequestValidator : AbstractValidator<GetCannibalizationCandidateRequest>
{
    public GetCannibalizationCandidateRequestValidator()
    {
        RuleFor(x => x.WebsiteId).NotEmpty();
        RuleFor(x => x.CandidateId).NotEmpty();
    }
}

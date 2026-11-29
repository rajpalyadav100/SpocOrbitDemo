using FluentValidation;

namespace SpocOrbit.Platform.Application.Queries.GetIssueHistory;

public class GetIssueHistoryRequestValidator : AbstractValidator<GetIssueHistoryRequest>
{
    public GetIssueHistoryRequestValidator()
    {
        RuleFor(x => x.WebsiteId).NotEmpty();
        RuleFor(x => x.FindingId).NotEmpty();
    }
}

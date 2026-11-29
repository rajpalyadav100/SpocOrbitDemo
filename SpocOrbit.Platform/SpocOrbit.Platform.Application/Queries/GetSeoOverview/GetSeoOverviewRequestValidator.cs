using FluentValidation;

namespace SpocOrbit.Platform.Application.Queries.GetSeoOverview;

/// <summary>DG-ON-001-BE: ids must be non-empty GUIDs; ownership is enforced by the service (404).</summary>
public class GetSeoOverviewRequestValidator : AbstractValidator<GetSeoOverviewRequest>
{
    public GetSeoOverviewRequestValidator()
    {
        RuleFor(x => x.WebsiteId).NotEmpty();
        RuleFor(x => x.CrawlJobId).NotEqual(Guid.Empty).When(x => x.CrawlJobId.HasValue);
    }
}

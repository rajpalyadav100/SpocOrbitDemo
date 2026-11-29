using FluentValidation;

namespace SpocOrbit.Platform.Application.Queries.ListAuditComparisons;

public class ListAuditComparisonsRequestValidator : AbstractValidator<ListAuditComparisonsRequest>
{
    public ListAuditComparisonsRequestValidator()
    {
        RuleFor(x => x.WebsiteId).NotEmpty();
        RuleFor(x => x.Page).GreaterThanOrEqualTo(1);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 100);
    }
}

using FluentValidation;
using SpocOrbit.Platform.Application.Cms;

namespace SpocOrbit.Platform.Application.Queries.ListCmsAuditLogs;

public class ListCmsAuditLogsRequestValidator : AbstractValidator<ListCmsAuditLogsRequest>
{
    public ListCmsAuditLogsRequestValidator()
    {
        RuleFor(x => x.WebsiteId).NotEmpty();
        RuleFor(x => x.PageNumber).GreaterThanOrEqualTo(1);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 100);
    }
}

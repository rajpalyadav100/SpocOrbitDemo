using FluentValidation;

namespace SpocOrbit.Platform.Application.Queries.GetAuditCleanupStatus;

public class GetAuditCleanupStatusRequestValidator : AbstractValidator<GetAuditCleanupStatusRequest>
{
    public GetAuditCleanupStatusRequestValidator()
    {
        RuleFor(x => x.WebsiteId).NotEqual(Guid.Empty).When(x => x.WebsiteId.HasValue);
    }
}

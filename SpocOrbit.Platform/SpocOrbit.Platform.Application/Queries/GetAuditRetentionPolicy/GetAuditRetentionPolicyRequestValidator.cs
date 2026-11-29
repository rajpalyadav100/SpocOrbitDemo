using FluentValidation;

namespace SpocOrbit.Platform.Application.Queries.GetAuditRetentionPolicy;

public class GetAuditRetentionPolicyRequestValidator : AbstractValidator<GetAuditRetentionPolicyRequest>
{
    public GetAuditRetentionPolicyRequestValidator()
    {
        RuleFor(x => x.WebsiteId).NotEqual(Guid.Empty).When(x => x.WebsiteId.HasValue);
    }
}

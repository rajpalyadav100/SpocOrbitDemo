using FluentValidation;

namespace SpocOrbit.Platform.Application.Queries.GetAuditSnapshot;

public class GetAuditSnapshotRequestValidator : AbstractValidator<GetAuditSnapshotRequest>
{
    public GetAuditSnapshotRequestValidator()
    {
        RuleFor(x => x.WebsiteId).NotEmpty();
        RuleFor(x => x.SnapshotId).NotEmpty();
    }
}

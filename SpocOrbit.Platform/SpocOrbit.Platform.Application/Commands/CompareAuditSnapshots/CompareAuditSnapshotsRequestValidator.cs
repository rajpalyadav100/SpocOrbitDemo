using FluentValidation;

namespace SpocOrbit.Platform.Application.Commands.CompareAuditSnapshots;

public class CompareAuditSnapshotsRequestValidator : AbstractValidator<CompareAuditSnapshotsRequest>
{
    public CompareAuditSnapshotsRequestValidator()
    {
        RuleFor(x => x.WebsiteId).NotEmpty();
        RuleFor(x => x.FromSnapshotId).NotEmpty();
        RuleFor(x => x.ToSnapshotId).NotEmpty().NotEqual(x => x.FromSnapshotId).WithMessage("Choose two different audits to compare.");
    }
}

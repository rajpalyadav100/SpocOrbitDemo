using FluentValidation;

namespace SpocOrbit.Platform.Application.Queries.ExportAuditSnapshot;

/// <summary>Design gap 6: both ids are required.</summary>
public class ExportAuditSnapshotRequestValidator : AbstractValidator<ExportAuditSnapshotRequest>
{
    public ExportAuditSnapshotRequestValidator()
    {
        RuleFor(x => x.WebsiteId).NotEmpty();
        RuleFor(x => x.SnapshotId).NotEmpty();
    }
}

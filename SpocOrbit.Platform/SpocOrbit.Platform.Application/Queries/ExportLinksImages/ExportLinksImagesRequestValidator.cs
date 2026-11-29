using FluentValidation;
using SpocOrbit.Platform.Application.Models.LinksImages;

namespace SpocOrbit.Platform.Application.Queries.ExportLinksImages;

public class ExportLinksImagesRequestValidator : AbstractValidator<ExportLinksImagesRequest>
{
    public ExportLinksImagesRequestValidator()
    {
        RuleFor(x => x.WebsiteId).NotEmpty();
        RuleFor(x => x.AuditId).NotEmpty();
        RuleFor(x => x.Scope).Must(v => v is not null && new[] { LinksImagesExportScopes.Issues, LinksImagesExportScopes.Links, LinksImagesExportScopes.Images }
                .Contains(v, StringComparer.OrdinalIgnoreCase))
            .WithMessage("Scope must be issues, links or images.");
        RuleFor(x => x.Search).MaximumLength(200);
        RuleFor(x => x.Category).MaximumLength(100);
        RuleFor(x => x.Format).MaximumLength(20);
        RuleFor(x => x.MinBytes).GreaterThanOrEqualTo(0).When(x => x.MinBytes.HasValue);
        RuleFor(x => x.MaxBytes).GreaterThanOrEqualTo(0).When(x => x.MaxBytes.HasValue);
        RuleFor(x => x.Type).Must(v => LinksImagesValidation.IsAllOrOneOf(v, "Link", "Image")).WithMessage("Type must be All, Link or Image.");
        RuleFor(x => x.Severity).Must(v => LinksImagesValidation.IsAllOrOneOf(v, LinksImagesValidation.Severities)).WithMessage("Severity must be All, Error, Warning or Info.");
        // Status is an issue status for scope=issues and an HTTP status filter for scope=links.
        RuleFor(x => x.Status).Must((x, v) => x.Scope.Equals(LinksImagesExportScopes.Links, StringComparison.OrdinalIgnoreCase)
                ? LinksImagesValidation.IsLinkStatus(v)
                : LinksImagesValidation.IsAllOrOneOf(v, LinksImagesValidation.IssueStatuses))
            .WithMessage("Unsupported status value.");
        RuleFor(x => x.RuleCode).Must(LinksImagesValidation.IsRuleCode).WithMessage("Rule codes look like LINK-001 or IMG-001.");
        RuleFor(x => x.LinkType).Must(v => LinksImagesValidation.IsAllOrOneOf(v, "Internal", "External")).WithMessage("LinkType must be All, Internal or External.");
        RuleFor(x => x.AltStatus).Must(v => LinksImagesValidation.IsAllOrOneOf(v, "Missing", "Empty", "Present")).WithMessage("AltStatus must be All, Missing, Empty or Present.");
        RuleFor(x => x.ValidationStatus).Must(v => LinksImagesValidation.IsAllOrOneOf(v, "NotChecked", "Available", "Broken", "Skipped", "Failed"))
            .WithMessage("Unsupported validation status.");
        RuleFor(x => x.Issue).Must(v => LinksImagesValidation.IsAllOrOneOf(v, "MissingAlt", "LargePayload", "MissingDimensions", "Broken"))
            .WithMessage("Issue must be All, MissingAlt, LargePayload, MissingDimensions or Broken.");
    }
}

using FluentValidation;

namespace SpocOrbit.Platform.Application.Queries.ExportRecommendations;

public class ExportRecommendationsRequestValidator : AbstractValidator<ExportRecommendationsRequest>
{
    public ExportRecommendationsRequestValidator()
    {
        RuleFor(x => x.WebsiteId).NotEmpty();
        RuleFor(x => x.AuditId).NotEmpty().When(x => x.AuditId.HasValue);
        RuleFor(x => x.Search).MaximumLength(200);
        RuleFor(x => x.Tag).MaximumLength(40); // GAP-31: same cap as a saved tag
        RuleFor(x => x).Must(x => !x.DateFrom.HasValue || !x.DateTo.HasValue || x.DateFrom <= x.DateTo).WithMessage("DateFrom must not be after DateTo.");
    }
}

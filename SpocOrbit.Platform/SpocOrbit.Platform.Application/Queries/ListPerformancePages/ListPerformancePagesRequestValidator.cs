using FluentValidation;
using SpocOrbit.Platform.Application.Models.Performance;

namespace SpocOrbit.Platform.Application.Queries.ListPerformancePages;

public class ListPerformancePagesRequestValidator : AbstractValidator<ListPerformancePagesRequest>
{
    public ListPerformancePagesRequestValidator()
    {
        RuleFor(x => x.WebsiteId).NotEmpty();
        RuleFor(x => x.Page).GreaterThanOrEqualTo(1);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 100);
        RuleFor(x => x.Search).MaximumLength(200);
        RuleFor(x => x.Device).Must(v => PerformanceValidation.IsAllOrOneOf(v, PerformanceValidation.Devices)).WithMessage("Device must be All, Mobile, Desktop, Tablet or Unknown.");
        RuleFor(x => x.Source).Must(v => PerformanceValidation.IsAllOrOneOf(v, PerformanceValidation.Sources)).WithMessage("Unsupported source.");
        RuleFor(x => x.MeasurementType).Must(v => PerformanceValidation.IsAllOrOneOf(v, PerformanceValidation.MeasurementTypes)).WithMessage("MeasurementType must be All, Lab or Field.");
        RuleFor(x => x.Rating).Must(v => PerformanceValidation.IsAllOrOneOf(v, PerformanceValidation.Ratings)).WithMessage("Rating must be All, Good, NeedsImprovement or Poor.");
        RuleFor(x => x.Metric).Must(PerformanceValidation.IsMetric).WithMessage("Unsupported metric.");
        RuleFor(x => x).Must(x => x.DateFrom is null || x.DateTo is null || x.DateFrom <= x.DateTo).WithName("DateFrom").WithMessage("DateFrom must not be after DateTo.");
        RuleFor(x => x.SortBy).Must(v => PerformanceValidation.IsEmptyOrOneOf(v, PerformanceValidation.PageSortFields)).WithMessage("Unsupported sort field.");
        RuleFor(x => x.SortDirection).Must(v => PerformanceValidation.IsEmptyOrOneOf(v, PerformanceValidation.SortDirections)).WithMessage("SortDirection must be ascending or descending.");
    }
}

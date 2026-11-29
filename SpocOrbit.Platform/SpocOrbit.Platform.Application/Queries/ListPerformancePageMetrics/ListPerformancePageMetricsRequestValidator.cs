using FluentValidation;
using SpocOrbit.Platform.Application.Models.Performance;

namespace SpocOrbit.Platform.Application.Queries.ListPerformancePageMetrics;

public class ListPerformancePageMetricsRequestValidator : AbstractValidator<ListPerformancePageMetricsRequest>
{
    public ListPerformancePageMetricsRequestValidator()
    {
        RuleFor(x => x.WebsiteId).NotEmpty();
        RuleFor(x => x.PageId).NotEmpty();
        RuleFor(x => x.Page).GreaterThanOrEqualTo(1);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 100);
        RuleFor(x => x.Device).Must(v => PerformanceValidation.IsAllOrOneOf(v, PerformanceValidation.Devices)).WithMessage("Device must be All, Mobile, Desktop, Tablet or Unknown.");
        RuleFor(x => x.MeasurementType).Must(v => PerformanceValidation.IsAllOrOneOf(v, PerformanceValidation.MeasurementTypes)).WithMessage("MeasurementType must be All, Lab or Field.");
        RuleFor(x => x.Metric).Must(PerformanceValidation.IsMetric).WithMessage("Unsupported metric.");
        RuleFor(x => x).Must(x => x.DateFrom is null || x.DateTo is null || x.DateFrom <= x.DateTo).WithName("DateFrom").WithMessage("DateFrom must not be after DateTo.");
    }
}

using FluentValidation;
using SpocOrbit.Platform.Application.Models.Performance;

namespace SpocOrbit.Platform.Application.Queries.GetPerformanceCoreWebVitals;

public class GetPerformanceCoreWebVitalsRequestValidator : AbstractValidator<GetPerformanceCoreWebVitalsRequest>
{
    public GetPerformanceCoreWebVitalsRequestValidator()
    {
        RuleFor(x => x.WebsiteId).NotEmpty();
        RuleFor(x => x.Device).Must(v => PerformanceValidation.IsAllOrOneOf(v, PerformanceValidation.Devices)).WithMessage("Device must be All, Mobile, Desktop, Tablet or Unknown.");
        RuleFor(x => x.MeasurementType).Must(v => PerformanceValidation.IsAllOrOneOf(v, PerformanceValidation.MeasurementTypes)).WithMessage("MeasurementType must be All, Lab or Field.");
        RuleFor(x => x).Must(x => x.DateFrom is null || x.DateTo is null || x.DateFrom <= x.DateTo).WithName("DateFrom").WithMessage("DateFrom must not be after DateTo.");
    }
}

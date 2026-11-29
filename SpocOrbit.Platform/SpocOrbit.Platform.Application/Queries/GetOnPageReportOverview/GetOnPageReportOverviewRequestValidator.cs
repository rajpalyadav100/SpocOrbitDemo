using FluentValidation;

namespace SpocOrbit.Platform.Application.Queries.GetOnPageReportOverview;

public class GetOnPageReportOverviewRequestValidator : AbstractValidator<GetOnPageReportOverviewRequest>
{
    public GetOnPageReportOverviewRequestValidator()
    {
        RuleFor(x => x).Must(x => x.From is null || x.To is null || x.From < x.To).WithMessage("'From' must be before 'To'.");
    }
}

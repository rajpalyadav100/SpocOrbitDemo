using SpocOrbit.Platform.Application.Verification;
using FluentValidation;

namespace SpocOrbit.Platform.Application.Queries.ListVerificationHistory;

public class ListVerificationHistoryRequestValidator : AbstractValidator<ListVerificationHistoryRequest>
{
    public ListVerificationHistoryRequestValidator()
    {
        RuleFor(x => x.PageSize).InclusiveBetween(1, VerificationLimits.MaxHistoryPageSize)
            .WithMessage($"pageSize must be between 1 and {VerificationLimits.MaxHistoryPageSize}.");
        RuleFor(x => x.Page).InclusiveBetween(1, 1000).WithMessage("page must be between 1 and 1000.");
    }
}

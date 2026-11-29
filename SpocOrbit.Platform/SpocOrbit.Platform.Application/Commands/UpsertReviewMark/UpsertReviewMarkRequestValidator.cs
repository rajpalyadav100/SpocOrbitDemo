using FluentValidation;

namespace SpocOrbit.Platform.Application.Commands.UpsertReviewMark;

public class UpsertReviewMarkRequestValidator : AbstractValidator<UpsertReviewMarkRequest>
{
    public UpsertReviewMarkRequestValidator()
    {
        RuleFor(x => x.Note).MaximumLength(1000).WithMessage("The note can be at most 1000 characters.");
    }
}

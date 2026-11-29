using FluentValidation;

namespace SpocOrbit.Platform.Application.Commands.RecordFixCopy;

public class RecordFixCopyRequestValidator : AbstractValidator<RecordFixCopyRequest>
{
    public RecordFixCopyRequestValidator()
    {
        RuleFor(x => x.RecommendationId).NotEmpty();
        RuleFor(x => x.CodeExampleId).NotEmpty().MaximumLength(40);
    }
}

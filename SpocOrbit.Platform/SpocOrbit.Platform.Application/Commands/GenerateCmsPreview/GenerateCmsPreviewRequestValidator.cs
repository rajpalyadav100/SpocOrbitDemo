using FluentValidation;
using SpocOrbit.Platform.Application.Cms;

namespace SpocOrbit.Platform.Application.Commands.GenerateCmsPreview;

public class GenerateCmsPreviewRequestValidator : AbstractValidator<GenerateCmsPreviewRequest>
{
    public GenerateCmsPreviewRequestValidator()
    {
        RuleFor(x => x.WebsiteId).NotEmpty();
        RuleFor(x => x.ConnectionId).NotEmpty();
        RuleFor(x => x.Items).NotEmpty();
        RuleForEach(x => x.Items).ChildRules(i => i.RuleFor(y => y.RecommendationId).NotEmpty());
    }
}

using FluentValidation;

namespace SpocOrbit.Platform.Application.Queries.GetOnPageSettings;

/// <summary>DG-ON-017: shape checks only.</summary>
public class GetOnPageSettingsRequestValidator : AbstractValidator<GetOnPageSettingsRequest>
{
    public GetOnPageSettingsRequestValidator()
    {
        RuleFor(x => x.WebsiteId).NotEmpty();
    }
}

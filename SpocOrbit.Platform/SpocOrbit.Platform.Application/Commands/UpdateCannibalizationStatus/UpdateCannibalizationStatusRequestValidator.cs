using FluentValidation;

namespace SpocOrbit.Platform.Application.Commands.UpdateCannibalizationStatus;

public class UpdateCannibalizationStatusRequestValidator : AbstractValidator<UpdateCannibalizationStatusRequest>
{
    public UpdateCannibalizationStatusRequestValidator()
    {
        RuleFor(x => x.WebsiteId).NotEmpty();
        RuleFor(x => x.CandidateId).NotEmpty();
        RuleFor(x => x.Status).Must(v => string.IsNullOrWhiteSpace(v) || new[] { "Open", "InReview", "Accepted", "Dismissed", "Resolved" }.Contains(v, StringComparer.OrdinalIgnoreCase)).WithMessage("Status must be Open, InReview, Accepted, Dismissed or Resolved.");
        RuleFor(x => x.Notes).MaximumLength(1000);
        RuleFor(x => x).Must(x => !string.IsNullOrWhiteSpace(x.Status) || x.Notes is not null).WithMessage("Provide a status and/or review notes.");
    }
}

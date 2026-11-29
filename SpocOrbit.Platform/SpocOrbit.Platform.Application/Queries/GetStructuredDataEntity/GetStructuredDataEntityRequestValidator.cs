using FluentValidation;
using SpocOrbit.Platform.Application.Models.StructuredData;

namespace SpocOrbit.Platform.Application.Queries.GetStructuredDataEntity;

public class GetStructuredDataEntityRequestValidator : AbstractValidator<GetStructuredDataEntityRequest>
{
    public GetStructuredDataEntityRequestValidator()
    {
        RuleFor(x => x.WebsiteId).NotEmpty();
        RuleFor(x => x.AuditId).NotEmpty();
        RuleFor(x => x.EntityId).NotEmpty();
    }
}

using FluentValidation;
using SpocOrbit.Platform.Application.Cms;

namespace SpocOrbit.Platform.Application.Commands.TestCmsConnection;

public class TestCmsConnectionRequestValidator : AbstractValidator<TestCmsConnectionRequest>
{
    public TestCmsConnectionRequestValidator()
    {
        RuleFor(x => x.WebsiteId).NotEmpty();
        RuleFor(x => x.ConnectionId).NotEmpty();
    }
}

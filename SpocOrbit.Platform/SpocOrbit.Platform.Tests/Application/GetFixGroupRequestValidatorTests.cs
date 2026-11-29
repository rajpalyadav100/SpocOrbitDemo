using FluentAssertions;
using SpocOrbit.Platform.Application.Queries.GetFixGroup;
using Xunit;

namespace SpocOrbit.Platform.Tests.Application;

/// <summary>GAP-02: the Fix Center rule page accepts the hyphenated On-Page rule codes and still rejects anything else.</summary>
public sealed class GetFixGroupRequestValidatorTests
{
    private static bool IsValid(string ruleCode) =>
        new GetFixGroupRequestValidator().Validate(new GetFixGroupRequest { RuleCode = ruleCode, Page = 1, PageSize = 10 })
            .Errors.All(e => e.PropertyName != nameof(GetFixGroupRequest.RuleCode));

    [Theory]
    [InlineData("LINK-001")]
    [InlineData("TECH-001")]
    [InlineData("SEO_TITLE_MISSING")]
    public void RuleCode_Allowed_Passes(string ruleCode) => IsValid(ruleCode).Should().BeTrue();

    [Theory]
    [InlineData("")]
    [InlineData("a b")]
    [InlineData("../x")]
    [InlineData("<script>")]
    public void RuleCode_NotAllowed_Fails(string ruleCode) => IsValid(ruleCode).Should().BeFalse();
}

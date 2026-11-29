using SpocOrbit.Platform.Application.Accessibility;
using SpocOrbit.Platform.Domain.Enum;
using FluentAssertions;
using Xunit;

namespace SpocOrbit.Platform.Tests.Application;

public class AxeRuleMapTests
{
    [Theory]
    [InlineData("color-contrast", "A11Y_COLOR_CONTRAST")]
    [InlineData("image-alt", "A11Y_IMAGE_ALT")]
    [InlineData("label", "A11Y_FORM_LABEL")]
    [InlineData("link-name", "A11Y_LINK_NAME")]
    [InlineData("html-has-lang", "A11Y_HTML_LANG_MISSING")]
    public void ToPlatformRuleCode_KnownAxeRule_ReturnsCuratedCode(string axeRuleId, string expected)
    {
        AxeRuleMap.ToPlatformRuleCode(axeRuleId).Should().Be(expected);
    }

    [Fact]
    public void ToPlatformRuleCode_UnknownAxeRule_FallsBackToDerivedCode()
    {
        // Any axe rule not in the curated list still gets a stable, valid platform code —
        // no finding is ever dropped just because we haven't explicitly mapped its rule yet.
        AxeRuleMap.ToPlatformRuleCode("some-brand-new-axe-rule").Should().Be("A11Y_SOME_BRAND_NEW_AXE_RULE");
    }

    [Theory]
    [InlineData("minor", A11yImpact.Minor)]
    [InlineData("moderate", A11yImpact.Moderate)]
    [InlineData("serious", A11yImpact.Serious)]
    [InlineData("critical", A11yImpact.Critical)]
    [InlineData("MODERATE", A11yImpact.Moderate)] // case-insensitive
    public void ParseImpact_ValidImpact_Parses(string impact, A11yImpact expected)
    {
        AxeRuleMap.ParseImpact(impact).Should().Be(expected);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("unknown-impact")]
    public void ParseImpact_MissingOrUnknown_ReturnsNull(string? impact)
    {
        AxeRuleMap.ParseImpact(impact).Should().BeNull();
    }

    [Theory]
    [InlineData(A11yImpact.Critical, A11ySeverity.Error)]
    [InlineData(A11yImpact.Serious, A11ySeverity.Error)]
    [InlineData(A11yImpact.Moderate, A11ySeverity.Warning)]
    [InlineData(A11yImpact.Minor, A11ySeverity.Info)]
    public void SeverityFor_MapsImpactToSeverity(A11yImpact impact, A11ySeverity expected)
    {
        AxeRuleMap.SeverityFor(impact).Should().Be(expected);
    }

    [Fact]
    public void SeverityFor_NoImpact_IsWarning_NeverError()
    {
        // Acceptance criteria: an automated result is never presented as a certified failure.
        // A manual-review case (no impact) must never come out as the highest severity.
        AxeRuleMap.SeverityFor(null).Should().Be(A11ySeverity.Warning);
    }
}

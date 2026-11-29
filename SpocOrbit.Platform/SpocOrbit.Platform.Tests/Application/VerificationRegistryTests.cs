using System.Text.RegularExpressions;
using SpocOrbit.Platform.Application.Fixes;
using SpocOrbit.Platform.Application.Verification;
using SpocOrbit.Platform.Domain.Enum;
using SpocOrbit.Platform.Infrastructure.PersistentAdapters.SqlServer.Migrations;
using FluentAssertions;
using Xunit;

namespace SpocOrbit.Platform.Tests.Application;

/// <summary>BE-FIX-002: every rule a scanner can emit has a decided verification strategy.</summary>
public class VerificationRegistryTests
{
    [Fact]
    public void EveryRuleWithAFixTemplate_HasARegistryEntry()
    {
        var codes = FixTemplateCatalog.All.SelectMany(t => t.RuleCodes).Distinct().ToList();
        codes.Should().NotBeEmpty();

        foreach (var code in codes.Where(c => c.StartsWith("SEO_", StringComparison.Ordinal)))
            VerificationRuleRegistry.RegisteredSeoRuleCodes.Should().Contain(code, $"{code} needs a verification strategy");
    }

    [Fact]
    public void EveryAccessibilityRule_IsReCheckedByAxe()
    {
        var assembly = typeof(SqlScriptMigrator).Assembly;
        var name = assembly.GetManifestResourceNames().Single(n => n.EndsWith("V017__accessibility_scanner.sql", StringComparison.Ordinal));
        using var reader = new StreamReader(assembly.GetManifestResourceStream(name)!);
        var codes = Regex.Matches(reader.ReadToEnd(), @"N'(A11Y_[A-Z0-9_]+)'").Select(m => m.Groups[1].Value).Distinct().ToList();
        codes.Should().HaveCountGreaterThan(30);

        foreach (var code in codes)
        {
            var info = VerificationRuleRegistry.Get(ProblemSource.Accessibility, code);
            info.Strategy.Should().Be(VerificationStrategy.AxeRule, code);
            info.UsesRendering.Should().BeTrue();
        }
    }

    [Fact]
    public void SeoRules_UsePageRule_ExceptTheOnesThatNeedACrawl_AndUnknownRulesAreNotSupported()
    {
        VerificationRuleRegistry.Get(ProblemSource.Seo, "SEO_TITLE_MISSING").Strategy.Should().Be(VerificationStrategy.PageRule);

        var needsCrawl = VerificationRuleRegistry.Get(ProblemSource.Seo, "SEO_NO_INTERNAL_LINKS");
        needsCrawl.IsSupported.Should().BeFalse();
        needsCrawl.UnsupportedReason.Should().NotBeNullOrWhiteSpace();

        VerificationRuleRegistry.Get(ProblemSource.Seo, "SEO_SOMETHING_NEW").IsSupported.Should().BeFalse();
    }
}

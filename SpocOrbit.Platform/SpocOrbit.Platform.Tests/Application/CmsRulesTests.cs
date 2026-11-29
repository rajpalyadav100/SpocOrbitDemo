using FluentAssertions;
using SpocOrbit.Platform.Application.Cms;
using SpocOrbit.Platform.Application.Configuration;
using SpocOrbit.Platform.Domain.Enum;
using Xunit;

namespace SpocOrbit.Platform.Tests.Application;

/// <summary>BE-ON-015: the pure CMS rules: approval hash, content validation, https-only site identifier.</summary>
public sealed class CmsRulesTests
{
    private static readonly Guid Connection = Guid.Parse("11111111-1111-1111-1111-111111111111");

    [Fact]
    public void ComputeHash_ChangesWhenAnyPreviewedPartChanges()
    {
        var baseline = CmsRules.ComputeHash(Connection, "pages:7", CmsChangeType.PageTitle, "Old", "New");

        baseline.Should().Be(CmsRules.ComputeHash(Connection, "pages:7", CmsChangeType.PageTitle, "Old", "New"));
        baseline.Should().NotBe(CmsRules.ComputeHash(Connection, "pages:7", CmsChangeType.PageTitle, "Old changed in CMS", "New"));
        baseline.Should().NotBe(CmsRules.ComputeHash(Connection, "pages:7", CmsChangeType.PageTitle, "Old", "New but edited"));
        baseline.Should().NotBe(CmsRules.ComputeHash(Connection, "pages:8", CmsChangeType.PageTitle, "Old", "New"));
        baseline.Should().NotBe(CmsRules.ComputeHash(Connection, "pages:7", CmsChangeType.MetaDescription, "Old", "New"));
    }

    [Fact]
    public void ValidateProposed_RejectsEmptyHtmlTooLongAndUnchangedValues()
    {
        var options = new CmsOptions();

        CmsRules.ValidateProposed(CmsChangeType.PageTitle, "A good new title", "Old title", options).Should().BeEmpty();
        CmsRules.ValidateProposed(CmsChangeType.PageTitle, "  ", "Old title", options).Should().NotBeEmpty();
        CmsRules.ValidateProposed(CmsChangeType.PageTitle, "<script>alert(1)</script>", "Old title", options).Should().NotBeEmpty();
        CmsRules.ValidateProposed(CmsChangeType.PageTitle, new string('a', options.MaxTitleLength + 1), "Old title", options).Should().NotBeEmpty();
        CmsRules.ValidateProposed(CmsChangeType.PageTitle, "Old title", "Old title", options).Should().NotBeEmpty();
    }

    [Theory]
    [InlineData("https://example.com/", true)]
    [InlineData("http://example.com", false)]
    [InlineData("https://user:pass@example.com", false)]
    [InlineData("https://example.com/?a=b", false)]
    public void TryNormalizeSiteIdentifier_AcceptsOnlyPlainHttpsAddresses(string value, bool expected) =>
        CmsRules.TryNormalizeSiteIdentifier(value, out _).Should().Be(expected);
}

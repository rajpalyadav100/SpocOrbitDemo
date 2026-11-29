using FluentAssertions;
using SpocOrbit.Platform.Application.Seo.Reports;
using Xunit;

namespace SpocOrbit.Platform.Tests.Application;

/// <summary>DG-ON-014: the report-time scoring rules (overall and section scores, change vs the previous audit, the Critical split). Pure functions: a missing input scores
/// null (unavailable), never 0, and every score is clamped to 0..100.</summary>
public sealed class OnPageScoringTests
{
    [Fact]
    public void OverallScore_FallsWithTheWeightedIssueDensity_AndIsClamped()
    {
        OnPageScoring.OverallScore(10, 0, 0, 0, 0).Should().Be(100);
        // weighted = 10*1 + 5*2 + 2*5 + 0.5*10 = 35 over 10 pages -> 100 - 10 * 3.5 = 65
        OnPageScoring.OverallScore(10, 1, 2, 5, 10).Should().Be(65);
        OnPageScoring.OverallScore(1, 50, 50, 50, 50).Should().Be(0);
        OnPageScoring.OverallScore(0, 0, 0, 0, 1).Should().Be(95, "an audit without pages is scored over one page, not divided by zero");
    }

    [Fact]
    public void SplitCritical_MovesHighIssuesOfTheIndexabilityCategory_AndNeverMoreThanTheHighCount()
    {
        OnPageScoring.SplitCritical(0, 10, 3).Should().Be((3, 7));
        OnPageScoring.SplitCritical(0, 2, 5).Should().Be((2, 0));
        OnPageScoring.SplitCritical(1, 4, 0).Should().Be((1, 4));
        OnPageScoring.SeverityLabel("High", "indexability").Should().Be("Critical");
        OnPageScoring.SeverityLabel("High", "Content").Should().Be("High");
        OnPageScoring.SeverityLabel("Medium", "Indexability").Should().Be("Medium");
    }

    [Fact]
    public void SectionScores_UseTheirOwnAnalysis_AndAreNullWhenThereIsNothingToScore()
    {
        OnPageScoring.TechnicalScore(0, 1, 1, 1).Should().BeNull();
        OnPageScoring.TechnicalScore(10, 2, 0, 0).Should().Be(90);                      // weighted 5 * 2 over 10 pages -> 100 - 10 * 1
        OnPageScoring.MetadataScore(0, 0, 0, 0).Should().BeNull();
        OnPageScoring.MetadataScore(10, 10, 5, 10).Should().Be(83);                     // (100 + 50 + 100) / 3
        OnPageScoring.ContentScore(null).Should().BeNull();
        OnPageScoring.ContentScore(72.4).Should().Be(72);
        OnPageScoring.SitemapScore(0, 0, 0).Should().BeNull();
        OnPageScoring.SitemapScore(100, 80, 20).Should().Be(90);                        // (80 + 0.5 * 20) / 100
    }

    [Fact]
    public void LinksAndPerformanceScores_CombineTheirInputs()
    {
        OnPageScoring.LinksScore(0, 0, 0, 0, 0).Should().BeNull();
        // 100 - 100 * (10 + 0.5 * 20) / 100 - 50 * 2 / 10 = 100 - 20 - 10
        OnPageScoring.LinksScore(100, 10, 20, 2, 10).Should().Be(70);
        OnPageScoring.PerformanceScore(null, null).Should().BeNull();
        OnPageScoring.PerformanceScore(80, null).Should().Be(80);
        OnPageScoring.PerformanceScore(80, 60).Should().Be(70);
    }

    [Fact]
    public void Change_IsTheDifferenceInPoints_AndNullWhenEitherScoreIsUnknown()
    {
        OnPageScoring.Change(92, 88).Should().Be(4);
        OnPageScoring.Change(70, 75).Should().Be(-5);
        OnPageScoring.Change(92, null).Should().BeNull();
        OnPageScoring.Change(null, 88).Should().BeNull();
    }
}

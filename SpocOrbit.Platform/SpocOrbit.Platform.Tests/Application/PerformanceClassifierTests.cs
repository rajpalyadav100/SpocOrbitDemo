using FluentAssertions;
using SpocOrbit.Platform.Application.Seo.Performance;
using SpocOrbit.Platform.Domain.Enum;
using Xunit;

namespace SpocOrbit.Platform.Tests.Application;

/// <summary>DG-ON-012.F1.3: Core Web Vitals classification boundaries (the boundary value belongs to the better class) and unavailable metrics (pure, no DB or network).</summary>
public sealed class PerformanceClassifierTests
{
    [Theory]
    [InlineData("LCP", 2500, PerformanceRating.Good)]
    [InlineData("LCP", 2501, PerformanceRating.NeedsImprovement)]
    [InlineData("LCP", 4000, PerformanceRating.NeedsImprovement)]
    [InlineData("LCP", 4001, PerformanceRating.Poor)]
    [InlineData("INP", 200, PerformanceRating.Good)]
    [InlineData("INP", 500, PerformanceRating.NeedsImprovement)]
    [InlineData("INP", 501, PerformanceRating.Poor)]
    [InlineData("CLS", 0.1, PerformanceRating.Good)]
    [InlineData("CLS", 0.25, PerformanceRating.NeedsImprovement)]
    [InlineData("CLS", 0.26, PerformanceRating.Poor)]
    public void Classify_UsesThePublishedThresholds(string metric, double value, PerformanceRating expected) =>
        PerformanceClassifier.Classify(metric, (decimal)value).Should().Be(expected);

    [Fact]
    public void Classify_MissingValueOrMetricWithoutThreshold_HasNoRating()
    {
        PerformanceClassifier.Classify("LCP", null).Should().BeNull();
        PerformanceClassifier.Classify("FCP", 1200m).Should().BeNull();
        PerformanceClassifier.RatingFor("FCP", 1200m, null).Should().BeNull();
        PerformanceClassifier.RatingFor("TTFB", 300m, "FAST").Should().Be("Good"); // the provider's own category is used where no threshold applies
    }
}

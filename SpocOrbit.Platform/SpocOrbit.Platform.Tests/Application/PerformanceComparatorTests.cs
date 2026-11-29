using FluentAssertions;
using SpocOrbit.Platform.Application.Models.Performance;
using SpocOrbit.Platform.Application.Seo.Performance;
using Xunit;

namespace SpocOrbit.Platform.Tests.Application;

/// <summary>DG-ON-012 Flow 2: the pure before/after comparison rules (direction of "better", percentage only when meaningful, Lab and Field never merged, unavailable instead of invented values).</summary>
public sealed class PerformanceComparatorTests
{
    private static PerformanceMetricRow Row(string code, decimal value, string device = "Mobile", string type = "Lab", string provider = "PageSpeed Insights") =>
        new() { MetricCode = code, MetricValue = value, Device = device, MeasurementType = type, Provider = provider, MeasuredAt = new DateTimeOffset(2026, 11, 1, 12, 0, 0, TimeSpan.Zero) };

    private static IReadOnlyList<FixComparisonRow> Compare(IReadOnlyList<PerformanceMetricRow> baseline, IReadOnlyList<PerformanceMetricRow> updated) =>
        PerformanceComparator.Compare(baseline, updated, () => new FixComparisonRow { Id = Guid.NewGuid() });

    [Fact]
    public void Compare_LowerIsBetterMetric_ReportsImprovementAndRegressionWithPercentage()
    {
        var rows = Compare(
            new[] { Row("LCP", 3000m), Row("INP", 100m), Row("CLS", 0.1m) },
            new[] { Row("LCP", 2000m), Row("INP", 150m), Row("CLS", 0.1m) });

        var lcp = rows.Single(r => r.MetricCode == "LCP");
        lcp.Outcome.Should().Be(PerformanceComparisonOutcomes.Improved);
        lcp.Difference.Should().Be(-1000m);
        lcp.ImprovementPercent.Should().Be(33.33m);

        var inp = rows.Single(r => r.MetricCode == "INP");
        inp.Outcome.Should().Be(PerformanceComparisonOutcomes.Regressed);
        inp.ImprovementPercent.Should().Be(-50m);

        rows.Single(r => r.MetricCode == "CLS").Outcome.Should().Be(PerformanceComparisonOutcomes.Unchanged);
    }

    [Fact]
    public void Compare_Score_HigherIsBetter()
    {
        var rows = Compare(new[] { Row("SCORE", 60m) }, new[] { Row("SCORE", 80m) });

        rows.Single().Outcome.Should().Be(PerformanceComparisonOutcomes.Improved);
        rows.Single().ImprovementPercent.Should().Be(33.33m);
    }

    [Fact]
    public void Compare_ZeroBaseline_HasNoPercentage()
    {
        var rows = Compare(new[] { Row("CLS", 0m) }, new[] { Row("CLS", 0.05m) });

        rows.Single().Outcome.Should().Be(PerformanceComparisonOutcomes.Regressed);
        rows.Single().ImprovementPercent.Should().BeNull();
    }

    [Fact]
    public void Compare_LabAndFieldOfTheSameMetric_AreNeverMerged()
    {
        var rows = Compare(new[] { Row("LCP", 3000m, type: "Lab") }, new[] { Row("LCP", 2000m, type: "Field") });

        rows.Should().HaveCount(2);
        rows.Should().OnlyContain(r => r.Outcome == PerformanceComparisonOutcomes.Unavailable && r.Difference == null && r.ImprovementPercent == null && r.UnavailableReason != null);
    }

    [Fact]
    public void Compare_OtherDeviceOrProvider_IsUnavailableNotCompared()
    {
        var otherDevice = Compare(new[] { Row("LCP", 3000m, device: "Mobile") }, new[] { Row("LCP", 2000m, device: "Desktop") });
        otherDevice.Should().HaveCount(2).And.OnlyContain(r => r.Outcome == PerformanceComparisonOutcomes.Unavailable);

        var otherProvider = Compare(new[] { Row("LCP", 3000m) }, new[] { Row("LCP", 2000m, provider: "Other provider") });
        otherProvider.Single().Outcome.Should().Be(PerformanceComparisonOutcomes.Unavailable);
        otherProvider.Single().Difference.Should().BeNull();
    }
}

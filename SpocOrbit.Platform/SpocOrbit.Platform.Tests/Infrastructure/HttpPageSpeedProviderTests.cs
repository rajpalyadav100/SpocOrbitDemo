using FluentAssertions;
using SpocOrbit.Platform.Infrastructure.ExternalServices.Seo;
using Xunit;

namespace SpocOrbit.Platform.Tests.Infrastructure;

/// <summary>DG-ON-012.F1.1: PageSpeed Insights response mapping: Lab (Lighthouse) and Field (CrUX) stay separate, the official score is used as is, origin-level CrUX data is used only when
/// the page has none and is flagged as origin data, TBT is read as the lab proxy for INP, and missing metrics are never invented (pure parsing, no network).</summary>
public sealed class HttpPageSpeedProviderTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 1, 12, 0, 0, TimeSpan.Zero);

    private const string Response =
        """
        {
          "lighthouseResult": {
            "lighthouseVersion": "12.0.0", "fetchTime": "2026-11-01T10:00:00.000Z",
            "configSettings": { "formFactor": "mobile", "throttlingMethod": "simulate", "locale": "en-US" },
            "categories": { "performance": { "score": 0.68 } },
            "audits": {
              "largest-contentful-paint": { "numericValue": 3200.4 },
              "cumulative-layout-shift": { "numericValue": 0.18 },
              "total-blocking-time": { "numericValue": 340.5 },
              "modern-image-formats": { "title": "Serve images in next-gen formats", "score": 0.2, "displayValue": "Potential savings of 1,200 ms",
                                        "details": { "overallSavingsMs": 1200, "overallSavingsBytes": 500000 } }
            }
          },
          "loadingExperience": {
            "metrics": {
              "LARGEST_CONTENTFUL_PAINT_MS": { "percentile": 2800, "category": "AVERAGE" },
              "CUMULATIVE_LAYOUT_SHIFT_SCORE": { "percentile": 8, "category": "FAST" },
              "INTERACTION_TO_NEXT_PAINT": { "percentile": 160, "category": "FAST" }
            }
          },
          "originLoadingExperience": {
            "metrics": {
              "INTERACTION_TO_NEXT_PAINT": { "percentile": 240, "category": "AVERAGE" },
              "LARGEST_CONTENTFUL_PAINT_MS": { "percentile": 3100, "category": "AVERAGE" }
            }
          }
        }
        """;

    [Fact]
    public void Parse_KeepsLabAndFieldApart_UsesTheOfficialScore_AndDoesNotInventMissingMetrics()
    {
        var result = HttpPageSpeedProvider.Parse(Response, Now);

        result.Score.Should().Be(68m);
        result.ProviderVersion.Should().Be("Lighthouse 12.0.0");
        result.MeasuredAt.Should().Be(new DateTimeOffset(2026, 11, 1, 10, 0, 0, TimeSpan.Zero));
        result.LabMetrics.Select(m => m.Code).Should().BeEquivalentTo("LCP", "CLS", "TBT"); // no Lab INP (Lighthouse cannot measure it), FCP, TTFB or SI: not returned
        result.LabMetrics.Single(m => m.Code == "TBT").Value.Should().Be(340.5m);
        result.FieldIsOrigin.Should().BeFalse(); // page-level data wins over the origin's
        result.FieldMetrics.Single(m => m.Code == "CLS").Value.Should().Be(0.08m); // CrUX reports CLS multiplied by 100
        result.FieldMetrics.Single(m => m.Code == "INP").Value.Should().Be(160m);
        result.Diagnostics.Should().ContainSingle(d => d.AuditId == "modern-image-formats" && d.SavingsMs == 1200m);
    }

    [Fact]
    public void Parse_OriginFallback_UsesOriginLevelDataFlaggedAsOrigin()
    {
        var fallback = Response.Replace("\"loadingExperience\": {", "\"loadingExperience\": { \"origin_fallback\": true,");
        var result = HttpPageSpeedProvider.Parse(fallback, Now);

        result.FieldIsOrigin.Should().BeTrue();
        result.FieldMetrics.Select(m => m.Code).Should().BeEquivalentTo("INP", "LCP"); // only the origin's metrics, never mixed with the page's
        result.FieldMetrics.Single(m => m.Code == "INP").Value.Should().Be(240m);
    }

    [Fact]
    public void Parse_EmptyResponse_YieldsNoMetricsAndNoScore()
    {

        var empty = HttpPageSpeedProvider.Parse("{}", Now);
        empty.Score.Should().BeNull();
        empty.LabMetrics.Should().BeEmpty();
        empty.FieldMetrics.Should().BeEmpty();
    }
}

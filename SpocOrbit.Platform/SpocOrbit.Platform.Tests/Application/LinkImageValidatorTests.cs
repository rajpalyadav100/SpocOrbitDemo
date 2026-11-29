using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using SpocOrbit.Platform.Application.Configuration;
using SpocOrbit.Platform.Application.Models.Crawl;
using SpocOrbit.Platform.Application.Seo.Links;
using SpocOrbit.Platform.Application.Services;
using SpocOrbit.Platform.Tests.TestSupport;
using Xunit;
using static SpocOrbit.Platform.Tests.TestSupport.ScriptedLinkFetcher;

namespace SpocOrbit.Platform.Tests.Application;

/// <summary>DG-ON-007: background validation behaviour (scripted fetcher, no network): 4xx/5xx are confirmed broken, transient failures are retried a bounded
/// number of times and never reported as broken, redirect chains are followed hop by hop and bounded, blocked destinations are skipped, and image
/// validation records content type and size from headers only.</summary>
public sealed class LinkImageValidatorTests
{
    private static LinkImageValidator Validator(ScriptedLinkFetcher fetcher, int maxHops = 5) =>
        new(fetcher, new LinksImagesOptions { RetryBackoffMilliseconds = 0, RequestsPerHostSecond = 0, MaxRetries = 2, MaxRedirectHops = maxHops },
            NullLogger<LinkImageValidator>.Instance);

    [Fact]
    public async Task Link_SharedRateGate_ReservesAHostSlotForEveryRequest()
    {
        // GAP-25: validation requests are paced through the shared per-host gate (rate > 0), so every process together keeps the rate.
        var gate = new FakeHostRateGate();
        var fetcher = new ScriptedLinkFetcher { Respond = (url, _) => Ok(url, 200) };
        var validator = new LinkImageValidator(fetcher, new LinksImagesOptions { RetryBackoffMilliseconds = 0, RequestsPerHostSecond = 1000, MaxRetries = 0 },
            NullLogger<LinkImageValidator>.Instance, gate, new CrawlerOptions());

        await validator.CheckLinkAsync("https://E.com/a");

        gate.Hosts.Should().Equal("e.com");
    }

    [Fact]
    public async Task Link_4xxIsConfirmedBroken_WithoutRetrying()
    {
        var fetcher = new ScriptedLinkFetcher { Respond = (url, _) => Ok(url, 404) };

        var r = await Validator(fetcher).CheckLinkAsync("https://e.com/gone");

        r.CheckStatus.Should().Be(LinkCheckStatuses.Checked);
        r.HttpStatus.Should().Be(404);
        r.IsBroken.Should().BeTrue();
        fetcher.Requests.Should().HaveCount(1);
    }

    [Fact]
    public async Task Link_NetworkFailureAndTimeout_AreRetriedBoundedly_AndNeverBroken()
    {
        var fetcher = new ScriptedLinkFetcher { Respond = (url, _) => Failure(url, FetchErrorKind.Timeout) };

        var r = await Validator(fetcher).CheckLinkAsync("https://e.com/slow");

        r.CheckStatus.Should().Be(LinkCheckStatuses.Failed);
        r.IsBroken.Should().BeNull();
        r.ErrorCode.Should().Be("TIMEOUT");
        fetcher.Requests.Should().HaveCount(3, "one attempt plus MaxRetries");
    }

    [Fact]
    public async Task Link_TransientFailureThenSuccess_IsChecked()
    {
        var fetcher = new ScriptedLinkFetcher { Respond = (url, call) => call == 1 ? Ok(url, 503) : Ok(url, 200) };

        var r = await Validator(fetcher).CheckLinkAsync("https://e.com/flaky");

        r.CheckStatus.Should().Be(LinkCheckStatuses.Checked);
        r.HttpStatus.Should().Be(200);
        r.IsBroken.Should().BeFalse();
    }

    [Fact]
    public async Task Link_RedirectChain_IsFollowedHopByHop_WithFinalUrl_AndStopsAtTheLimit()
    {
        var fetcher = new ScriptedLinkFetcher
        {
            Respond = (url, _) => url switch
            {
                "https://e.com/a" => Ok(url, 301, chain: new[] { "https://e.com/b" }),
                "https://e.com/b" => Ok(url, 302, chain: new[] { "https://e.com/c" }),
                _ => Ok(url, 200)
            }
        };

        var followed = await Validator(fetcher).CheckLinkAsync("https://e.com/a");
        followed.HttpStatus.Should().Be(200);
        followed.Hops.Should().Be(2);
        followed.FinalUrl.Should().Be("https://e.com/c");

        var bounded = await Validator(new ScriptedLinkFetcher { Respond = fetcher.Respond }, maxHops: 1).CheckLinkAsync("https://e.com/a");
        bounded.ErrorCode.Should().Be("REDIRECT_LIMIT");
        bounded.IsBroken.Should().BeFalse();
    }

    [Fact]
    public async Task Link_BlockedDestination_IsSkipped_NotRetried_AndNotBroken()
    {
        var fetcher = new ScriptedLinkFetcher { Respond = (url, _) => Failure(url, FetchErrorKind.Blocked) };

        var r = await Validator(fetcher).CheckLinkAsync("https://internal.example/x");

        r.CheckStatus.Should().Be(LinkCheckStatuses.Skipped);
        r.IsBroken.Should().BeNull();
        r.ErrorCode.Should().Be("BLOCKED");
        fetcher.Requests.Should().HaveCount(1);
    }

    [Fact]
    public async Task Image_RecordsContentTypeFormatAndSizeFromHeaders_AndRejectsNonImages()
    {
        var fetcher = new ScriptedLinkFetcher
        {
            Respond = (url, _) => url.EndsWith("a.png") ? Ok(url, 200, "image/png", 123456)
                : url.EndsWith("b.svg") ? Ok(url, 200, "image/svg+xml", 900)
                : url.EndsWith("gone.png") ? Ok(url, 404)
                : Ok(url, 200, "text/html")
        };
        var v = Validator(fetcher);

        var png = await v.CheckImageAsync("https://e.com/a.png");
        png.Status.Should().Be(ImageCheckStatuses.Available);
        png.Format.Should().Be("png");
        png.Bytes.Should().Be(123456L);
        (await v.CheckImageAsync("https://e.com/b.svg")).Format.Should().Be("svg");
        (await v.CheckImageAsync("https://e.com/gone.png")).Status.Should().Be(ImageCheckStatuses.Broken);

        var html = await v.CheckImageAsync("https://e.com/page");
        html.Status.Should().Be(ImageCheckStatuses.Skipped);
        html.ErrorCode.Should().Be("UNSUPPORTED_CONTENT_TYPE");
    }

    [Fact]
    public async Task Image_ReadsNaturalDimensionsFromHeaderBytes_OnlyWhenAsked()
    {
        // GAP-29: the leading bytes come from the same request; with no header budget the image is still validated, without dimensions.
        var fetcher = new ScriptedLinkFetcher { Respond = (url, _) => Ok(url, 200, "image/png", 50_000) with { BodyPrefix = ImageDimensionReaderTests.Png(400, 300) } };
        var v = Validator(fetcher);

        var sized = await v.CheckImageAsync("https://e.com/a.png", 65_536);
        sized.Status.Should().Be(ImageCheckStatuses.Available);
        (sized.NaturalWidth, sized.NaturalHeight).Should().Be((400, 300));
        sized.HeaderBytesRead.Should().BeGreaterThan(0);
        sized.Bytes.Should().Be(50_000L, "the file size is still the declared Content-Length");

        var headersOnly = await v.CheckImageAsync("https://e.com/a.png", 0);
        headersOnly.Status.Should().Be(ImageCheckStatuses.Available);
        headersOnly.NaturalWidth.Should().BeNull();
        fetcher.Limits.Select(l => l.ImagePrefixBytes).Should().Equal(65_536, 0);
    }
}

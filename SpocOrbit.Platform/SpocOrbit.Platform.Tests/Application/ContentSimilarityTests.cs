using FluentAssertions;
using SpocOrbit.Platform.Application.Configuration;
using SpocOrbit.Platform.Application.Seo.Content;
using Xunit;
using static SpocOrbit.Platform.Tests.TestSupport.ContentTestData;

namespace SpocOrbit.Platform.Tests.Application;

/// <summary>DG-ON-006: similarity candidates - identical, near-identical and unrelated content, multilingual text, one pair per two pages,
/// and the CONTENT-002 / CONTENT-009 rules built on them.</summary>
public sealed class ContentSimilarityTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 1, 0, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Identical_NearIdentical_AndUnrelatedContent_AreClassifiedSeparately()
    {
        var a = Page("/a", Words(400, "x"));
        var b = Page("/b", Words(400, "x"));            // identical to a
        var near = Page("/near", Words(400, "x", 50));   // a few words edited
        var unrelated = Page("/other", Words(400, "q"));

        var ctx = new ContentAuditContext(new[] { a, b, near, unrelated }, new ContentAnalysisOptions(), Now);
        var result = ctx.Similarity;

        result.ExactGroups.Should().ContainSingle().Which.Select(p => p.Url).Should().BeEquivalentTo("https://e.com/a", "https://e.com/b");

        // Each unordered pair appears once, identical pages are not repeated as near pairs, and the score is a candidate score below 1.
        result.Pairs.Should().HaveCount(2);
        result.Pairs.Select(p => new[] { p.PrimaryPageId, p.SimilarPageId }.OrderBy(x => x).ToArray())
            .Select(ids => (ids[0], ids[1])).Distinct().Should().HaveCount(2);
        result.Pairs.Should().OnlyContain(p => p.Score >= 0.85 && p.Score < 1.0 && (p.PrimaryUrl.EndsWith("/near") || p.SimilarUrl.EndsWith("/near")));
        result.GroupIdByPage.Keys.Should().NotContain(unrelated.CrawlPageId);
        result.GroupIdByPage[a.CrawlPageId].Should().Be(result.GroupIdByPage[near.CrawlPageId]);

        new DuplicateMainContentRule().Evaluate(ctx).Select(f => f.Url).Should().BeEquivalentTo("https://e.com/a", "https://e.com/b");
        var similar = new SimilarContentRule().Evaluate(ctx).ToList();
        similar.Select(f => f.Url).Should().BeEquivalentTo("https://e.com/a", "https://e.com/b", "https://e.com/near");
        similar.Should().OnlyContain(f => f.Score >= 0.85 && f.RelatedUrl != null);
    }

    [Fact]
    public void Multilingual_SpacelessText_IsComparedByCharacterShingles()
    {
        var a = Page("/ja/a", Han(200), language: "zh");
        var near = Page("/ja/b", Han(200, 50), language: "zh");
        var unrelated = Page("/ja/c", new string(Enumerable.Range(0, 200).Select(i => (char)(0x6000 + i)).ToArray()), language: "zh");

        var pairs = new ContentAuditContext(new[] { a, near, unrelated }, new ContentAnalysisOptions(), Now).Similarity.Pairs;

        pairs.Should().ContainSingle().Which.Score.Should().BeGreaterOrEqualTo(0.85);
    }

    [Fact]
    public void ShortPages_AndPagesWithoutMainContent_AreNotCompared()
    {
        var short1 = Page("/s1", Words(20, "s"));
        var short2 = Page("/s2", Words(20, "s"));
        var failed = Page("/f", null, analyzable: false);

        var result = new ContentAuditContext(new[] { short1, short2, failed }, new ContentAnalysisOptions(), Now).Similarity;

        result.ExactGroups.Should().BeEmpty();
        result.Pairs.Should().BeEmpty();
    }
}

using SpocOrbit.Platform.Application.Seo.Content;

namespace SpocOrbit.Platform.Tests.TestSupport;

/// <summary>DG-ON-006: builders for pure content-analysis tests. Words are unique tokens, so similarity is fully controlled by the test.</summary>
internal static class ContentTestData
{
    /// <summary>Space-separated unique words. When <paramref name="changeEvery"/> is set, every n-th word is replaced (a small edit).</summary>
    public static string Words(int count, string prefix, int changeEvery = 0) =>
        string.Join(' ', Enumerable.Range(0, count).Select(i => changeEvery > 0 && i % changeEvery == changeEvery - 1 ? $"{prefix}chg{i}" : $"{prefix}w{i}"));

    /// <summary>A distinct-character CJK text (no spaces), optionally with every n-th character replaced.</summary>
    public static string Han(int count, int changeEvery = 0) =>
        new(Enumerable.Range(0, count).Select(i => (char)((changeEvery > 0 && i % changeEvery == changeEvery - 1 ? 0x5000 : 0x4E00) + i)).ToArray());

    public static ContentPage Page(string path, string? text, string type = ContentPageTypes.General, IReadOnlyList<ContentHeading>? headings = null,
        bool analyzable = true, string? title = "Title", string? language = "en", DateTimeOffset? date = null) => new()
    {
        CrawlPageId = Guid.NewGuid(),
        Url = "https://e.com" + path,
        Title = title,
        Language = language,
        ExtractionStatus = analyzable ? "Completed" : "Failed",
        PageType = type,
        Headings = headings ?? new[] { new ContentHeading(1, "Heading") },
        IsAnalyzable = analyzable,
        MainText = text,
        DateSignal = date
    };
}

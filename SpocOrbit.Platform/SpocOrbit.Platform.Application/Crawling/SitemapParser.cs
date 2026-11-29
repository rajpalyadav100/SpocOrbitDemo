using System.Xml;

namespace SpocOrbit.Platform.Application.Crawling;

/// <summary>DG-ON-002: outcome of parsing one sitemap document. <see cref="Error"/> is set (and the lists are empty) for invalid XML.</summary>
public sealed record SitemapParseResult(bool IsIndex, IReadOnlyList<string> Locations, string? Error);

/// <summary>
/// Pure sitemap XML parser supporting &lt;urlset&gt; and &lt;sitemapindex&gt;. DTDs and external entities are prohibited so a
/// hostile sitemap cannot trigger XXE or entity-expansion attacks; entry count is capped.
/// </summary>
public static class SitemapParser
{
    public const int MaxEntriesPerFile = 50_000;

    public static SitemapParseResult Parse(string? xml, int maxEntries = MaxEntriesPerFile)
    {
        if (string.IsNullOrWhiteSpace(xml))
        {
            return new SitemapParseResult(false, Array.Empty<string>(), "Sitemap is empty.");
        }

        var settings = new XmlReaderSettings
        {
            DtdProcessing = DtdProcessing.Prohibit,
            XmlResolver = null,
            IgnoreComments = true,
            IgnoreWhitespace = true
        };

        var locations = new List<string>();
        var isIndex = false;
        var sawRoot = false;
        try
        {
            using var reader = XmlReader.Create(new StringReader(xml), settings);
            var more = reader.Read();
            while (more)
            {
                if (reader.NodeType == XmlNodeType.Element)
                {
                    if (!sawRoot)
                    {
                        sawRoot = true;
                        if (reader.LocalName.Equals("sitemapindex", StringComparison.OrdinalIgnoreCase))
                        {
                            isIndex = true;
                        }
                        else if (!reader.LocalName.Equals("urlset", StringComparison.OrdinalIgnoreCase))
                        {
                            return new SitemapParseResult(false, Array.Empty<string>(), "Not a sitemap document.");
                        }
                    }
                    else if (reader.LocalName.Equals("loc", StringComparison.OrdinalIgnoreCase))
                    {
                        // ReadElementContentAsString already advances past the element, so do not Read() again.
                        var loc = reader.ReadElementContentAsString().Trim();
                        if (loc.Length > 0 && locations.Count < maxEntries)
                        {
                            locations.Add(loc);
                        }
                        more = !reader.EOF;
                        continue;
                    }
                }

                more = reader.Read();
            }
        }
        catch (XmlException)
        {
            return new SitemapParseResult(false, Array.Empty<string>(), "Sitemap XML is invalid.");
        }

        return new SitemapParseResult(isIndex, locations, null);
    }
}

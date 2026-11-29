using System.Xml;

namespace SpocOrbit.Platform.Application.Crawling;

/// <summary>BE-ON-008: one &lt;url&gt; or &lt;sitemap&gt; entry exactly as written in the document (no interpretation; empty <see cref="Loc"/> when missing).</summary>
public sealed record SitemapEntry(string Loc, string? LastMod, string? ChangeFreq, string? Priority);

/// <summary>BE-ON-008: outcome of parsing one sitemap document. <see cref="Error"/> is set (entries empty) for invalid XML; <see cref="Truncated"/> when the
/// entry cap was reached and the rest was ignored.</summary>
public sealed record SitemapDocument(bool IsIndex, IReadOnlyList<SitemapEntry> Entries, bool Truncated, string? Error, int? ErrorLine, int? ErrorColumn);

/// <summary>
/// BE-ON-008: pure sitemap parser for &lt;urlset&gt; and &lt;sitemapindex&gt; that also reads lastmod, changefreq and priority and reports line/column
/// evidence for malformed XML. DTDs and external resolution are prohibited (no XXE, no entity expansion), the entry count is capped and only a short parser
/// message is returned, never the document. The caller has already decoded the bytes (the XML encoding declaration is therefore not re-applied). The older
/// <see cref="SitemapParser"/> stays in use by the crawl and is not changed.
/// </summary>
public static class SitemapXmlParser
{
    private const int MaxMessageChars = 300;

    public static SitemapDocument Parse(string? xml, int maxEntries)
    {
        if (string.IsNullOrWhiteSpace(xml))
        {
            return Fail("Sitemap is empty.", null, null);
        }

        var settings = new XmlReaderSettings
        {
            DtdProcessing = DtdProcessing.Prohibit,
            XmlResolver = null,
            IgnoreComments = true,
            IgnoreWhitespace = true,
            IgnoreProcessingInstructions = true
        };

        var entries = new List<SitemapEntry>();
        var isIndex = false;
        var sawRoot = false;
        var truncated = false;
        var inEntry = false;
        string? loc = null, lastMod = null, freq = null, priority = null;

        try
        {
            using var reader = XmlReader.Create(new StringReader(xml), settings);
            var more = reader.Read();
            while (more)
            {
                if (reader.NodeType == XmlNodeType.Element)
                {
                    var name = reader.LocalName.ToLowerInvariant();
                    if (!sawRoot)
                    {
                        sawRoot = true;
                        if (name == "sitemapindex")
                        {
                            isIndex = true;
                        }
                        else if (name != "urlset")
                        {
                            return Fail("Not a sitemap document: the root element must be <urlset> or <sitemapindex>.", null, null);
                        }
                    }
                    else if (name is "url" or "sitemap")
                    {
                        inEntry = true;
                        loc = lastMod = freq = priority = null;
                    }
                    else if (inEntry && reader.Prefix.Length == 0 && name is "loc" or "lastmod" or "changefreq" or "priority")
                    {
                        // Prefixed elements (image:loc, video:loc, xhtml:link) belong to sitemap extensions and are not the entry's own fields.
                        // ReadElementContentAsString advances past the element, so the loop must not Read() again.
                        var value = reader.ReadElementContentAsString().Trim();
                        switch (name)
                        {
                            case "loc": loc = value; break;
                            case "lastmod": lastMod = value; break;
                            case "changefreq": freq = value; break;
                            default: priority = value; break;
                        }
                        more = !reader.EOF;
                        continue;
                    }
                }
                else if (reader.NodeType == XmlNodeType.EndElement && inEntry && reader.LocalName.ToLowerInvariant() is "url" or "sitemap")
                {
                    inEntry = false;
                    if (entries.Count >= maxEntries)
                    {
                        truncated = true;
                        break;
                    }
                    entries.Add(new SitemapEntry(loc ?? string.Empty, lastMod, freq, priority));
                }

                more = reader.Read();
            }
        }
        catch (XmlException ex)
        {
            var message = ex.Message.Length > MaxMessageChars ? ex.Message[..MaxMessageChars] : ex.Message;
            return Fail(message, ex.LineNumber > 0 ? ex.LineNumber : null, ex.LinePosition > 0 ? ex.LinePosition : null);
        }

        return sawRoot
            ? new SitemapDocument(isIndex, entries, truncated, null, null, null)
            : Fail("Sitemap has no root element.", null, null);
    }

    private static SitemapDocument Fail(string message, int? line, int? column) =>
        new(false, Array.Empty<SitemapEntry>(), false, message, line, column);
}

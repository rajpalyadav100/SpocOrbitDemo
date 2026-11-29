namespace SpocOrbit.Platform.Domain.Enum;

public enum SeoCategory
{
    Content = 0,        // title, meta description, H1
    Indexability = 1,   // canonical, robots, sitemap
    Links = 2,          // broken links, redirects, internal links
    Media = 3,          // image alt
    Security = 4,       // HTTPS, mixed content
    StructuredData = 5, // JSON-LD / schema.org
    CanonicalRedirects = 6 // DG-ON-004: canonical + redirect rules ("Canonical & Redirects")
}

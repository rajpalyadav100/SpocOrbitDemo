using System.Text.Json.Nodes;

namespace SpocOrbit.Platform.Application.Seo.StructuredData;

/// <summary>Expected value shape of a schema property.</summary>
public enum PropKind { Text, Url, Number, Date, Object, TextOrObject, Image, Enum }

/// <summary>One property of a maintained schema definition. <see cref="Types"/> restricts nested entities, <see cref="Values"/> lists enumeration members.</summary>
public sealed record PropertyDef(string Name, PropKind Kind, string[]? Types = null, string[]? Values = null);

/// <summary>One maintained schema definition. <see cref="RichResultMissing"/> is present only for types whose documented rich-result requirements are modeled;
/// it returns the missing requirements (empty = the documented requirements are met). It never promises that a rich result is displayed.</summary>
public sealed class SchemaDefinition
{
    public required string Type { get; init; }
    public required string[] Required { get; init; }
    public required string[] Recommended { get; init; }
    public required IReadOnlyDictionary<string, PropertyDef> Properties { get; init; }
    public Func<JsonObject, IReadOnlyList<string>>? RichResultMissing { get; init; }
    public string? RichResultName { get; init; }
}

/// <summary>
/// BE-ON-009: the maintained, versioned schema definitions used by the validation engine (kept in the Application layer, never in controllers or frontend code).
/// A definition change that alters validation results bumps <see cref="Version"/>; the version is persisted with every entity and finding, so history stays
/// traceable. Covers the types named in the story plus the nested types they reference. Subtypes without their own definition map to a parent through
/// <see cref="Aliases"/> (for example NewsArticle -> Article).
/// </summary>
public static class SchemaDefinitionCatalog
{
    public const string Version = "sd-1.0.0";
    public const string Source = "SpocOrbit.SchemaCatalog";

    private static readonly string[] Availability =
        { "InStock", "OutOfStock", "PreOrder", "SoldOut", "Discontinued", "LimitedAvailability", "OnlineOnly", "InStoreOnly", "BackOrder", "PreSale" };
    private static readonly string[] EventStatus = { "EventScheduled", "EventCancelled", "EventMovedOnline", "EventPostponed", "EventRescheduled" };
    private static readonly string[] AttendanceMode = { "OfflineEventAttendanceMode", "OnlineEventAttendanceMode", "MixedEventAttendanceMode" };

    private static readonly Dictionary<string, string> Aliases = new(StringComparer.OrdinalIgnoreCase)
    {
        ["NewsArticle"] = "Article", ["BlogPosting"] = "Article", ["TechArticle"] = "Article", ["AggregateOffer"] = "Offer",
        ["Store"] = "LocalBusiness", ["Restaurant"] = "LocalBusiness", ["ProfessionalService"] = "LocalBusiness",
        ["Corporation"] = "Organization", ["NGO"] = "Organization", ["ItemPage"] = "WebPage", ["CollectionPage"] = "WebPage"
    };

    private static readonly Dictionary<string, SchemaDefinition> Definitions = Build();

    /// <summary>The definition of a normalized type name (aliases resolved), or null when the type is not covered.</summary>
    public static SchemaDefinition? Find(string normalizedType)
    {
        var key = Aliases.TryGetValue(normalizedType, out var parent) ? parent : normalizedType;
        return Definitions.GetValueOrDefault(key);
    }

    public static IReadOnlyCollection<string> SupportedTypes => Definitions.Keys;

    public static bool Has(JsonObject o, string key) =>
        o.TryGetPropertyValue(key, out var v) && v switch
        {
            null => false,
            JsonValue jv when jv.TryGetValue<string>(out var s) => !string.IsNullOrWhiteSpace(s),
            JsonArray a => a.Count > 0,
            _ => true
        };

    private static PropertyDef T(string n) => new(n, PropKind.Text);
    private static PropertyDef U(string n) => new(n, PropKind.Url);
    private static PropertyDef N(string n) => new(n, PropKind.Number);
    private static PropertyDef D(string n) => new(n, PropKind.Date);
    private static PropertyDef I(string n) => new(n, PropKind.Image);
    private static PropertyDef O(string n, params string[] types) => new(n, PropKind.Object, types);
    private static PropertyDef TO(string n, params string[] types) => new(n, PropKind.TextOrObject, types);
    private static PropertyDef E(string n, string[] values) => new(n, PropKind.Enum, null, values);

    private static SchemaDefinition Def(string type, string[] required, string[] recommended, PropertyDef[] props,
        Func<JsonObject, IReadOnlyList<string>>? rich = null, string? richName = null) =>
        new()
        {
            Type = type, Required = required, Recommended = recommended, Properties = props.ToDictionary(p => p.Name, StringComparer.Ordinal),
            RichResultMissing = rich, RichResultName = richName
        };

    private static Dictionary<string, SchemaDefinition> Build()
    {
        var list = new[]
        {
            Def("Product", new[] { "name" }, new[] { "image", "description", "offers", "brand", "sku", "aggregateRating", "review" },
                new[] { T("name"), I("image"), T("description"), O("offers", "Offer"), TO("brand", "Brand", "Organization"), T("sku"), T("mpn"), T("gtin"),
                        O("aggregateRating", "AggregateRating"), O("review", "Review"), U("url") },
                p => Has(p, "offers") || Has(p, "review") || Has(p, "aggregateRating") ? Array.Empty<string>() : new[] { "offers, review or aggregateRating" },
                "Product snippet"),
            Def("Article", new[] { "headline" }, new[] { "image", "datePublished", "dateModified", "author" },
                new[] { T("headline"), I("image"), D("datePublished"), D("dateModified"), TO("author", "Person", "Organization"), TO("publisher", "Organization", "Person"),
                        T("description"), U("url"), T("articleBody") },
                p => new[] { "image", "datePublished" }.Where(k => !Has(p, k)).ToList(), "Article"),
            Def("Organization", new[] { "name" }, new[] { "url", "logo", "sameAs", "contactPoint", "address" },
                new[] { T("name"), U("url"), I("logo"), U("sameAs"), O("contactPoint", "ContactPoint"), TO("address", "PostalAddress"), T("description"), T("telephone"), T("email") }),
            Def("LocalBusiness", new[] { "name", "address" }, new[] { "telephone", "openingHoursSpecification", "geo", "image", "url", "priceRange" },
                new[] { T("name"), TO("address", "PostalAddress"), T("telephone"), T("openingHours"), O("openingHoursSpecification"), O("geo"), I("image"), U("url"),
                        T("priceRange"), T("description"), O("aggregateRating", "AggregateRating") }),
            Def("BreadcrumbList", new[] { "itemListElement" }, Array.Empty<string>(),
                new[] { O("itemListElement", "ListItem"), T("name") },
                p => p["itemListElement"] is JsonArray a && a.Count >= 2 ? Array.Empty<string>() : new[] { "at least two itemListElement entries" }, "Breadcrumb"),
            Def("FAQPage", new[] { "mainEntity" }, Array.Empty<string>(), new[] { O("mainEntity", "Question"), T("name") }),
            Def("WebPage", Array.Empty<string>(), new[] { "name", "description" },
                new[] { T("name"), T("description"), U("url"), D("datePublished"), D("dateModified"), I("primaryImageOfPage"), O("breadcrumb", "BreadcrumbList"), T("inLanguage") }),
            Def("WebSite", new[] { "url" }, new[] { "name" }, new[] { U("url"), T("name"), O("potentialAction"), T("inLanguage"), T("description") }),
            Def("Event", new[] { "name", "startDate", "location" }, new[] { "description", "image", "endDate", "offers", "eventStatus", "eventAttendanceMode" },
                new[] { T("name"), D("startDate"), D("endDate"), TO("location", "Place", "VirtualLocation", "PostalAddress"), T("description"), I("image"), O("offers", "Offer"),
                        E("eventStatus", EventStatus), E("eventAttendanceMode", AttendanceMode), TO("organizer", "Organization", "Person"), TO("performer", "Person", "Organization") },
                p => new[] { "name", "startDate", "location" }.Where(k => !Has(p, k)).ToList(), "Event"),
            Def("Person", new[] { "name" }, new[] { "url", "image", "jobTitle", "sameAs" },
                new[] { T("name"), U("url"), I("image"), T("jobTitle"), U("sameAs"), T("email"), T("telephone"), TO("address", "PostalAddress") }),
            Def("Service", new[] { "name" }, new[] { "description", "provider", "serviceType", "areaServed" },
                new[] { T("name"), T("description"), TO("provider", "Organization", "Person", "LocalBusiness"), T("serviceType"), TO("areaServed"), O("offers", "Offer"), U("url") }),
            Def("Review", new[] { "itemReviewed", "reviewRating", "author" }, new[] { "datePublished", "reviewBody" },
                new[] { O("itemReviewed"), O("reviewRating", "Rating"), TO("author", "Person", "Organization"), D("datePublished"), T("reviewBody"), T("name") }),
            Def("Offer", new[] { "price", "priceCurrency" }, new[] { "availability", "url", "priceValidUntil" },
                new[] { N("price"), T("priceCurrency"), E("availability", Availability), U("url"), D("priceValidUntil"), T("itemCondition"), O("seller") }),
            Def("Brand", new[] { "name" }, Array.Empty<string>(), new[] { T("name"), U("url"), I("logo") }),
            Def("AggregateRating", new[] { "ratingValue" }, new[] { "reviewCount", "bestRating" },
                new[] { N("ratingValue"), N("reviewCount"), N("ratingCount"), N("bestRating"), N("worstRating") }),
            Def("Rating", new[] { "ratingValue" }, new[] { "bestRating" }, new[] { N("ratingValue"), N("bestRating"), N("worstRating") }),
            Def("ListItem", new[] { "position" }, new[] { "name", "item" }, new[] { N("position"), T("name"), TO("item") }),
            Def("Question", new[] { "name", "acceptedAnswer" }, Array.Empty<string>(), new[] { T("name"), O("acceptedAnswer", "Answer"), T("text") }),
            Def("Answer", new[] { "text" }, Array.Empty<string>(), new[] { T("text"), D("dateCreated"), U("url") }),
            Def("PostalAddress", Array.Empty<string>(), new[] { "streetAddress", "addressLocality", "addressCountry" },
                new[] { T("streetAddress"), T("addressLocality"), T("addressRegion"), T("postalCode"), T("addressCountry") }),
            Def("ContactPoint", Array.Empty<string>(), new[] { "telephone", "contactType" }, new[] { T("telephone"), T("contactType"), T("email"), T("areaServed") }),
            Def("ImageObject", Array.Empty<string>(), new[] { "url" }, new[] { U("url"), U("contentUrl"), N("width"), N("height"), T("caption") }),
            Def("Place", Array.Empty<string>(), new[] { "name", "address" }, new[] { T("name"), TO("address", "PostalAddress"), O("geo") })
        };
        return list.ToDictionary(d => d.Type, StringComparer.Ordinal);
    }
}

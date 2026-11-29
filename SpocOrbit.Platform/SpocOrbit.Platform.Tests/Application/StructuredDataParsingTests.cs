using System.Text;
using System.Text.Json.Nodes;
using FluentAssertions;
using SpocOrbit.Platform.Application.Configuration;
using SpocOrbit.Platform.Application.Extraction;
using SpocOrbit.Platform.Application.Seo.StructuredData;
using SpocOrbit.Platform.Domain.Enum;
using Xunit;

namespace SpocOrbit.Platform.Tests.Application;

/// <summary>BE-ON-009: pure unit tests of the JSON-LD and Microdata parsers, type normalization and the validation engine. The HTML goes through the real
/// page-facts extractor, so the tests cover the same node the worker reads (no DB, no network).</summary>
public sealed class StructuredDataParsingTests
{
    private static readonly StructuredDataOptions Options = new();

    private static string Page(string body) => $"<html><head><title>t</title></head><body>{body}</body></html>";

    private static string LdScript(string json) => $"<script type=\"application/ld+json\">{json}</script>";

    /// <summary>Extracts and parses every structured-data block of the page like the service does.</summary>
    private static List<ParsedEntity> Parse(string html, StructuredDataOptions? options = null)
    {
        options ??= Options;
        var facts = HtmlFactsExtractor.Extract(html, "https://example.com/p", "text/html", null);
        var blocks = JsonNode.Parse(facts.StructuredDataJson!)!.AsArray();
        var result = new List<ParsedEntity>();
        for (var i = 0; i < blocks.Count; i++)
        {
            var format = blocks[i]!["format"]!.GetValue<string>();
            result.AddRange(format == "json-ld" ? JsonLdParser.Parse(blocks[i]!, i, options) : MicrodataParser.Parse(blocks[i]!, i, options));
        }
        return result;
    }

    [Fact]
    public void JsonLd_ValidOrganization_ParsesAndValidatesAsValid_WithRichResultNotEvaluated()
    {
        var json = """
            {"@context":"https://schema.org","@type":"Organization","name":"Acme","url":"https://acme.test","logo":"https://acme.test/logo.png",
             "sameAs":["https://social.test/acme"],"contactPoint":{"@type":"ContactPoint","telephone":"+1-555-0100","contactType":"sales"},
             "address":{"@type":"PostalAddress","streetAddress":"1 Main","addressLocality":"Pune","addressCountry":"IN"}}
            """;

        var entity = Parse(Page(LdScript(json))).Single();
        var evaluation = StructuredDataEvaluator.Evaluate(entity);

        entity.Parsing.Should().Be(StructuredDataParsingStatus.Valid);
        entity.SchemaType.Should().Be("Organization");
        entity.TypeSupport.Should().Be(StructuredDataTypeSupport.Supported);
        evaluation.Validation.Should().Be(StructuredDataValidationStatus.Valid);
        evaluation.RichResult.Should().Be(StructuredDataRichResult.NotEvaluated);
    }

    [Fact]
    public void JsonLd_InvalidSyntax_IsInvalidParsing_NotValidated_AndReportsSd001WithSnippet()
    {
        var entity = Parse(Page(LdScript("{\"@type\": \"Product\", \"name\": }"))).Single();
        var evaluation = StructuredDataEvaluator.Evaluate(entity);

        entity.Parsing.Should().Be(StructuredDataParsingStatus.Invalid);
        evaluation.Validation.Should().Be(StructuredDataValidationStatus.NotValidated);
        evaluation.Findings.Should().ContainSingle(f => f.RuleCode == "SD-001").Which.Evidence.Should().Contain("\"name\"");
    }

    [Fact]
    public void JsonLd_MissingContextAndMissingType_AreReportedAsParsingIssues()
    {
        var noContext = Parse(Page(LdScript("{\"@type\":\"Product\",\"name\":\"A\"}"))).Single();
        var noType = Parse(Page(LdScript("{\"@context\":\"https://schema.org\",\"name\":\"A\"}"))).Single();

        noContext.Parsing.Should().Be(StructuredDataParsingStatus.Invalid);
        noContext.Issues.Should().Contain(i => i.Code == ParseIssueCodes.MissingContext);
        noType.Parsing.Should().Be(StructuredDataParsingStatus.Invalid);
        noType.Issues.Should().Contain(i => i.Code == ParseIssueCodes.MissingType);
        StructuredDataEvaluator.Evaluate(noType).Findings.Should().Contain(f => f.RuleCode == "SD-003" && f.Property == "@type");
    }

    [Fact]
    public void JsonLd_GraphAndArray_YieldOneEntityEach_AndNestedTypesAreNormalized()
    {
        var graph = """
            {"@context":"https://schema.org","@graph":[
              {"@type":"WebSite","url":"https://example.com","name":"Ex"},
              {"@type":"https://schema.org/Organization","name":"Acme"}]}
            """;
        var list = "[{\"@context\":\"https://schema.org\",\"@type\":\"Person\",\"name\":\"A\"},{\"@context\":\"https://schema.org\",\"@type\":\"Person\",\"name\":\"B\"}]";

        var entities = Parse(Page(LdScript(graph) + LdScript(list)));

        entities.Select(e => e.SchemaType).Should().Equal("WebSite", "Organization", "Person", "Person");
        entities[1].OriginalType.Should().Be("https://schema.org/Organization");
        entities.Select(e => e.EntityKey).Should().OnlyHaveUniqueItems();
    }

    [Fact]
    public void JsonLd_OversizedPayload_IsFailedSafelyWithoutAffectingOtherBlocks()
    {
        var big = "{\"@context\":\"https://schema.org\",\"@type\":\"Product\",\"name\":\"A\",\"description\":\"" + new string('x', 25_000) + "\"}";
        var ok = "{\"@context\":\"https://schema.org\",\"@type\":\"Person\",\"name\":\"B\"}";

        var entities = Parse(Page(LdScript(big) + LdScript(ok)));

        entities[0].Parsing.Should().Be(StructuredDataParsingStatus.Failed);
        entities[0].Issues.Should().Contain(i => i.Code == ParseIssueCodes.Oversized);
        entities[1].Parsing.Should().Be(StructuredDataParsingStatus.Valid);
    }

    [Fact]
    public void JsonLd_EntityNestedBeyondMaxDepth_IsFailed()
    {
        var nested = "\"leaf\"";
        for (var i = 0; i < 12; i++) nested = "{\"a\":" + nested + "}";
        var json = "{\"@context\":\"https://schema.org\",\"@type\":\"Thing\",\"deep\":" + nested + "}";

        var entity = Parse(Page(LdScript(json))).Single();

        entity.Parsing.Should().Be(StructuredDataParsingStatus.Failed);
        entity.Issues.Should().Contain(i => i.Code == ParseIssueCodes.TooDeep);
    }

    [Theory]
    [InlineData("https://schema.org/Product", "Product")]
    [InlineData("http://schema.org/FAQPage", "FAQPage")]
    [InlineData("schema:Article", "Article")]
    [InlineData("Event", "Event")]
    [InlineData("https://example.com/Thing", null)]
    [InlineData("not a type", null)]
    public void SchemaType_IsNormalized_AndForeignVocabularyIsNotASchemaOrgType(string input, string? expected) =>
        SchemaTypeNormalizer.Normalize(input).Should().Be(expected);

    [Fact]
    public void Microdata_NestedItems_AreExtractedWithTypeAndProperties()
    {
        var html = Page("""
            <div itemscope itemtype="https://schema.org/Product"><span itemprop="name">Shoe</span>
              <div itemprop="offers" itemscope itemtype="https://schema.org/Offer"><span itemprop="price">10</span><meta itemprop="priceCurrency" content="USD"></div></div>
            """);

        var entity = Parse(html).Single();

        entity.SourceFormat.Should().Be(StructuredDataFormats.Microdata);
        entity.SchemaType.Should().Be("Product");
        entity.Parsing.Should().Be(StructuredDataParsingStatus.Valid);
        entity.Data!["offers"]!["price"]!.GetValue<string>().Should().Be("10");
        entity.Data["offers"]!["priceCurrency"]!.GetValue<string>().Should().Be("USD");
    }

    [Fact]
    public void Microdata_ItemscopeWithoutItemtype_IsMalformed_AndReportsSd006()
    {
        var entity = Parse(Page("<div itemscope><span itemprop=\"name\">x</span></div>")).Single();
        var evaluation = StructuredDataEvaluator.Evaluate(entity);

        entity.Parsing.Should().Be(StructuredDataParsingStatus.Invalid);
        evaluation.Findings.Should().Contain(f => f.RuleCode == "SD-006");
    }

    [Fact]
    public void UnsupportedSchemaType_IsParsedValid_ButNotValidated_WithSd004AndUnknownRichResult()
    {
        var entity = Parse(Page(LdScript("{\"@context\":\"https://schema.org\",\"@type\":\"Spaceship\",\"name\":\"X\"}"))).Single();
        var evaluation = StructuredDataEvaluator.Evaluate(entity);

        entity.Parsing.Should().Be(StructuredDataParsingStatus.Valid);
        entity.TypeSupport.Should().Be(StructuredDataTypeSupport.Unsupported);
        evaluation.Validation.Should().Be(StructuredDataValidationStatus.NotValidated);
        evaluation.RichResult.Should().Be(StructuredDataRichResult.Unknown);
        evaluation.Findings.Should().Contain(f => f.RuleCode == "SD-004");
    }

    [Fact]
    public void ParsingValid_DoesNotMeanValidationPassed_AndValidationDoesNotImplyRichResult()
    {
        // A Product with only a name parses fine, but recommended properties are missing and the documented rich-result requirements are not met.
        var entity = Parse(Page(LdScript("{\"@context\":\"https://schema.org\",\"@type\":\"Product\",\"name\":\"A\"}"))).Single();
        var evaluation = StructuredDataEvaluator.Evaluate(entity);

        entity.Parsing.Should().Be(StructuredDataParsingStatus.Valid);
        evaluation.Validation.Should().Be(StructuredDataValidationStatus.Warning);
        evaluation.RichResult.Should().Be(StructuredDataRichResult.NotEligible);
        evaluation.Findings.Should().Contain(f => f.RuleCode == "SD-007" && f.Property == "offers");
        evaluation.Findings.Single(f => f.RuleCode == "SD-008").Message.Should().MatchRegex("does not guarantee|informational");
    }

    [Fact]
    public void MissingRequiredProperty_ReportsSd002_AndInvalidDate_ReportsSd010()
    {
        var article = Parse(Page(LdScript("{\"@context\":\"https://schema.org\",\"@type\":\"Article\",\"datePublished\":\"yesterday\"}"))).Single();
        var evaluation = StructuredDataEvaluator.Evaluate(article);

        evaluation.Findings.Should().Contain(f => f.RuleCode == "SD-002" && f.Property == "headline");
        evaluation.Findings.Should().Contain(f => f.RuleCode == "SD-010" && f.Property == "datePublished");
        evaluation.Validation.Should().Be(StructuredDataValidationStatus.Invalid);
    }

    [Fact]
    public void InvalidPropertyValue_AndNestedOfferStructure_AreValidatedWithDottedPaths()
    {
        var json = """
            {"@context":"https://schema.org","@type":"Product","name":"A","offers":{"@type":"Offer","price":"cheap","priceCurrency":"USD","availability":"https://schema.org/Maybe"}}
            """;
        var evaluation = StructuredDataEvaluator.Evaluate(Parse(Page(LdScript(json))).Single());

        evaluation.Findings.Should().Contain(f => f.RuleCode == "SD-003" && f.Property == "offers.price");
        evaluation.Findings.Should().Contain(f => f.RuleCode == "SD-003" && f.Property == "offers.availability");
        evaluation.Properties.Should().Contain(p => p.Property == "offers.priceCurrency" && p.Status == "Valid");
    }

    [Fact]
    public void RepeatedIdenticalEntity_ReportsSd009_AndSameIdWithDifferentContent_ReportsSd005()
    {
        var a = "{\"@context\":\"https://schema.org\",\"@type\":\"Organization\",\"@id\":\"https://e.test/#org\",\"name\":\"Acme\"}";
        var b = "{\"@context\":\"https://schema.org\",\"@type\":\"Organization\",\"@id\":\"https://e.test/#org\",\"name\":\"Other\"}";

        var duplicates = StructuredDataEvaluator.EvaluatePage(Parse(Page(LdScript(a) + LdScript(a))));
        var conflicts = StructuredDataEvaluator.EvaluatePage(Parse(Page(LdScript(a) + LdScript(b))));

        duplicates.Should().ContainSingle().Which.Finding.RuleCode.Should().Be("SD-009");
        conflicts.Should().ContainSingle().Which.Finding.RuleCode.Should().Be("SD-005");
    }

    [Fact]
    public void MicrodataExtractor_PageWithoutMicrodata_ReturnsNull_AndNeverThrowsOnBrokenMarkup()
    {
        MicrodataExtractor.Extract("<html><body><p>hello</p></body></html>", 20_000).Should().BeNull();
        var broken = new StringBuilder("<div itemscope itemtype=\"https://schema.org/Thing\"><span itemprop=\"name\"");
        var act = () => MicrodataExtractor.Extract(broken.ToString(), 20_000);
        act.Should().NotThrow();
    }
}

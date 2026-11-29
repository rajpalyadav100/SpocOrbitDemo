using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;
using SpocOrbit.Platform.Domain.Enum;

namespace SpocOrbit.Platform.Application.Seo.StructuredData;

/// <summary>BE-ON-009: source formats persisted in <c>SEO_StructuredData.source_format</c>.</summary>
public static class StructuredDataFormats
{
    public const string JsonLd = "JsonLd";
    public const string Microdata = "Microdata";
}

/// <summary>BE-ON-009: parser issue codes. They map to rules in <see cref="StructuredDataEvaluator"/> (syntax SD-001, Microdata SD-006, vocabulary SD-004, the rest SD-003).</summary>
public static class ParseIssueCodes
{
    public const string InvalidSyntax = "INVALID_SYNTAX";
    public const string MissingContext = "MISSING_CONTEXT";
    public const string InvalidContext = "INVALID_CONTEXT";
    public const string MissingType = "MISSING_TYPE";
    public const string InvalidType = "INVALID_TYPE";
    public const string InvalidStructure = "INVALID_STRUCTURE";
    public const string Oversized = "OVERSIZED";
    public const string TooDeep = "TOO_DEEP";
    public const string TooManyProperties = "TOO_MANY_PROPERTIES";
    public const string Timeout = "TIMEOUT";
    public const string LimitExceeded = "LIMIT_EXCEEDED";
    public const string ParseError = "PARSE_ERROR";
    public const string MalformedMicrodata = "MALFORMED_MICRODATA";
    public const string UnsupportedVocabulary = "UNSUPPORTED_VOCABULARY";
}

/// <summary>A parser finding with evidence (a bounded source snippet, never executed).</summary>
public sealed record ParseIssue(string Code, string Message, string? Property = null, string? Snippet = null);

/// <summary>One detected structured-data entity (or one unreadable block) before validation. <see cref="Raw"/> is the original representation,
/// <see cref="Data"/> the normalized tree (types without the schema.org prefix, no @context).</summary>
public sealed record ParsedEntity(
    string SourceFormat,
    string EntityKey,
    string? OriginalType,
    string? SchemaType,
    StructuredDataTypeSupport TypeSupport,
    string? EntityId,
    string? Name,
    JsonObject? Data,
    string? Raw,
    StructuredDataParsingStatus Parsing,
    IReadOnlyList<ParseIssue> Issues,
    string ContentHash);

/// <summary>Property-level validation row (nested properties use a dotted path such as <c>offers.price</c>).</summary>
public sealed record PropertyResult(string Property, string? Value, string Status, string? Message, string? RuleCode);

/// <summary>An actionable finding of one entity; becomes a row in <c>seo_findings</c> and an affected item of the rule in the run snapshot.</summary>
public sealed record EntityFinding(string RuleCode, string SchemaType, string? Property, string Message, string? Evidence, string Recommendation);

/// <summary>Outcome of validating one entity. Parsing, validation and rich-result status are three independent values.</summary>
public sealed record EntityEvaluation(
    StructuredDataValidationStatus Validation,
    StructuredDataRichResult RichResult,
    IReadOnlyList<PropertyResult> Properties,
    IReadOnlyList<EntityFinding> Findings,
    IReadOnlyList<string> Errors,
    IReadOnlyList<string> Warnings);

internal static class SdHash
{
    public static string Hex(string value) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value)));

    /// <summary>Stable key of one entity inside a page so reprocessing the same crawl never inserts it twice.</summary>
    public static string EntityKey(string format, int block, int index, string raw) => Hex($"{format}|{block}|{index}|{raw}");
}

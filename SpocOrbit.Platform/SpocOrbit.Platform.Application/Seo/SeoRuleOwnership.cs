using SpocOrbit.Platform.Application.Models.Seo;
using SpocOrbit.Platform.Application.Seo.Metadata;
using SpocOrbit.Platform.Application.Seo.Technical;
using SpocOrbit.Platform.Domain.Enum;

namespace SpocOrbit.Platform.Application.Seo;

/// <summary>GAP-05: how a superseded (alias) rule code is treated. Recode: the crawl-time finding is stored under the owner code, so it
/// merges with the owner module's finding (same <c>code|url</c> fingerprint). Disabled: the alias no longer produces findings.</summary>
public enum SeoRuleAliasTreatment
{
    Recode,
    Disabled
}

/// <summary>GAP-05: one superseded rule code and the single rule that now owns the check.</summary>
public sealed record SeoRuleAlias(string AliasCode, string OwnerCode, string OwnerModule, SeoRuleAliasTreatment Treatment);

/// <summary>
/// GAP-05: one owner per SEO check. Metadata owns title / meta description / H1, Links &amp; Images owns links and image alt, Technical
/// owns indexability, canonical and (GAP-08) HTTPS / mixed content. Every duplicate code of another engine is an alias of its owner: crawl-time <c>SEO_*</c> codes are
/// re-coded (or disabled when their fingerprint cannot match the owner's), duplicate <c>TECH-*</c> rules are disabled in
/// <c>dbo.seo_technical_rules</c> (V092). Aliases are never deleted: history keeps the old code and reads map it with <see cref="OwnerOf"/>.
/// Code-defined and versioned: a change to the map bumps <see cref="Version"/> and the crawler rule-set version.
/// </summary>
public static class SeoRuleOwnership
{
    public const string Version = "1.1.0"; // 1.1.0 (GAP-08): SEO_NOT_HTTPS -> TECH-012, SEO_MIXED_CONTENT -> TECH-013

    public const string MetadataModule = "Metadata";
    public const string LinksImagesModule = "LinksImages";
    public const string TechnicalModule = "Technical";

    public static IReadOnlyList<SeoRuleAlias> Aliases { get; } = new[]
    {
        Recode("SEO_TITLE_MISSING", "META-001", MetadataModule),
        Disable("TECH-001", "META-001", MetadataModule),
        Disable("TECH-002", "META-002", MetadataModule),
        Recode("SEO_META_DESC_MISSING", "META-003", MetadataModule),
        Disable("TECH-003", "META-003", MetadataModule),
        Recode("SEO_H1_MISSING", "HEAD-001", MetadataModule),
        Disable("TECH-008", "HEAD-001", MetadataModule),
        Recode("SEO_H1_MULTIPLE", "HEAD-002", MetadataModule),
        Disable("TECH-009", "HEAD-002", MetadataModule),
        // IMG-001 is fingerprinted per image (code|page|image), SEO_IMG_ALT_MISSING per page: a re-coded row would never merge, so disable.
        Disable("SEO_IMG_ALT_MISSING", "IMG-001", LinksImagesModule),
        Disable("TECH-010", "IMG-001", LinksImagesModule),
        Disable("TECH-007", "LINK-001", LinksImagesModule),
        Disable("TECH-006", "LINK-005", LinksImagesModule),
        Recode("SEO_NOINDEX", "TECH-004", TechnicalModule),
        Recode("SEO_CANONICAL_MISSING", "TECH-005", TechnicalModule),
        Recode("SEO_CANONICAL_MISMATCH", "TECH-005", TechnicalModule),
        // GAP-08: HTTPS and mixed content move to the Technical module (both fingerprinted per page, so the rows merge).
        Recode("SEO_NOT_HTTPS", "TECH-012", TechnicalModule),
        Recode("SEO_MIXED_CONTENT", "TECH-013", TechnicalModule)
    };

    // Owner values a re-coded crawl-time finding is stored with, so the crawl-time and module writers never flip the shared row.
    // Metadata values come from its catalog (persisted with category Content); Technical values mirror the V031 seed.
    private static readonly IReadOnlyDictionary<string, (SeoCategory Category, SeoSeverity Severity, string Name)> RecodedOwners =
        new Dictionary<string, (SeoCategory, SeoSeverity, string)>(StringComparer.Ordinal)
        {
            ["META-001"] = Metadata("META-001"),
            ["META-003"] = Metadata("META-003"),
            ["HEAD-001"] = Metadata("HEAD-001"),
            ["HEAD-002"] = Metadata("HEAD-002"),
            ["TECH-004"] = (TechnicalCategories.ToSeoCategory("Indexability"), SeoSeverity.Warning, "Noindex Directive Found"),
            ["TECH-005"] = (TechnicalCategories.ToSeoCategory("Canonical & Redirects"), SeoSeverity.Warning, "Canonical Issues"),
            // GAP-08: mirror the V094 seed.
            ["TECH-012"] = (TechnicalCategories.ToSeoCategory("Security"), SeoSeverity.Error, "Page Not Served over HTTPS"),
            ["TECH-013"] = (TechnicalCategories.ToSeoCategory("Security"), SeoSeverity.Warning, "Mixed Content")
        };

    private static readonly IReadOnlyDictionary<string, SeoRuleAlias> ByAlias =
        Aliases.ToDictionary(a => a.AliasCode, StringComparer.OrdinalIgnoreCase);

    /// <summary>Every superseded code (reads exclude them from the current set; history keeps them).</summary>
    public static IReadOnlyList<string> SupersededCodes { get; } = Aliases.Select(a => a.AliasCode).ToArray();

    /// <summary>The code that owns <paramref name="ruleCode"/>'s check; the code itself when it is not an alias.</summary>
    public static string OwnerOf(string ruleCode) =>
        ruleCode is not null && ByAlias.TryGetValue(ruleCode, out var alias) ? alias.OwnerCode : ruleCode!;

    public static bool IsSuperseded(string? ruleCode) => ruleCode is not null && ByAlias.ContainsKey(ruleCode);

    public static SeoRuleAlias? Find(string? ruleCode) => ruleCode is not null && ByAlias.TryGetValue(ruleCode, out var a) ? a : null;

    public static IReadOnlyList<string> AliasesOf(string ownerCode) =>
        Aliases.Where(a => a.OwnerCode.Equals(ownerCode, StringComparison.OrdinalIgnoreCase)).Select(a => a.AliasCode).ToList();

    /// <summary>
    /// Applies the ownership map to crawl-time findings before they are persisted: re-coded findings take the owner code, the owner's
    /// category / severity / name and the crawled page URL (the URL the module engines fingerprint), so both writers update one row;
    /// disabled aliases are dropped. Findings of non-aliased rules pass through unchanged.
    /// </summary>
    public static IReadOnlyList<RuleFinding> Apply(IReadOnlyList<RuleFinding> findings, SeoPageContext page)
    {
        var result = new List<RuleFinding>(findings.Count);
        foreach (var f in findings)
        {
            var alias = Find(f.RuleCode);
            if (alias is null)
            {
                result.Add(f);
                continue;
            }
            if (alias.Treatment == SeoRuleAliasTreatment.Disabled) continue;

            var owner = RecodedOwners[alias.OwnerCode];
            result.Add(f with
            {
                RuleCode = alias.OwnerCode,
                Category = owner.Category,
                Severity = owner.Severity,
                Url = PageUrl(page),
                Description = owner.Name
            });
        }
        return result;
    }

    /// <summary>Module engines fingerprint <c>crawl_pages.url</c> (the requested, normalized URL). Use it unless the page redirected
    /// elsewhere; then the final URL is the page the finding describes.</summary>
    private static string PageUrl(SeoPageContext page) =>
        SameResource(page.RequestedUrl, page.FinalUrl) ? page.RequestedUrl : page.FinalUrl;

    private static bool SameResource(string requested, string final)
    {
        if (string.Equals(requested, final, StringComparison.Ordinal)) return true;
        if (!Uri.TryCreate(requested, UriKind.Absolute, out var a) || !Uri.TryCreate(final, UriKind.Absolute, out var b)) return false;
        static string Key(Uri u) => $"{u.Scheme}://{u.Host}:{u.Port}{u.AbsolutePath.TrimEnd('/')}{u.Query}".ToLowerInvariant();
        return Key(a) == Key(b);
    }

    private static (SeoCategory, SeoSeverity, string) Metadata(string code)
    {
        var def = MetadataRuleCatalog.Find(code) ?? throw new InvalidOperationException($"{code} is not in the metadata catalog.");
        return (SeoCategory.Content, def.Severity, def.RuleName);
    }

    private static SeoRuleAlias Recode(string alias, string owner, string module) => new(alias, owner, module, SeoRuleAliasTreatment.Recode);
    private static SeoRuleAlias Disable(string alias, string owner, string module) => new(alias, owner, module, SeoRuleAliasTreatment.Disabled);
}

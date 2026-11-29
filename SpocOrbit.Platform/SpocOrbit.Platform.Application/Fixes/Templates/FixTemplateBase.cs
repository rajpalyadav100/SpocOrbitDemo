using System.Security.Cryptography;
using System.Text;

namespace SpocOrbit.Platform.Application.Fixes.Templates;

/// <summary>What one element-level fix produced.</summary>
public sealed record ElementOutcome(
    string After,
    string? Notes,
    IReadOnlyList<PlaceholderDto> Placeholders,
    bool ValueDerived = false,
    bool AssumedValue = false,
    string? Before = null,
    IReadOnlyDictionary<string, object?>? Metadata = null);

/// <summary>Shared plumbing for templates (BE-FIX-001): the element loop, safety checks and example construction, so
/// each concrete template only says how to change one element.</summary>
public abstract class FixTemplateBase : IFixTemplate
{
    public const int MaxElementExamples = 5;
    public const int MaxOtherSelectors = 20;

    protected FixTemplateBase(string templateKey, int version, string fixType, int baseConfidence, params string[] ruleCodes)
    {
        TemplateKey = templateKey;
        Version = version;
        FixType = fixType;
        BaseConfidence = baseConfidence;
        RuleCodes = ruleCodes;
    }

    public string TemplateKey { get; }
    public int Version { get; }
    public string FixType { get; }
    public int BaseConfidence { get; }
    public IReadOnlyList<string> RuleCodes { get; }

    public abstract FixDraft Generate(FixContext context);

    protected static PlaceholderDto Ph(string text, string hint) => new($"[{text}]", hint);

    /// <summary>Stable, non-random short id derived from facts (never a random value, so output is reproducible).</summary>
    protected static string Hash8(string value) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value)))[..8].ToLowerInvariant();

    /// <summary>Builds one code example per affected element (first five), skipping and flagging unsafe or unreadable ones.</summary>
    /// <param name="fix">Receives the sanitized element HTML and its tag; returns null when it can't produce code.</param>
    /// <param name="allowRootTag">True when the template targets this very tag (e.g. iframe), so the safety guard accepts it.</param>
    protected FixDraft BuildElementDraft(FixContext ctx, string language, Func<string, bool>? allowRootTag,
        Func<FixElement, string, string, ElementOutcome?> fix)
    {
        var draft = new FixDraft(FixType);
        if (ctx.Elements.Count == 0)
        {
            draft.FixType = FixTypes.GuidanceOnly;
            draft.EvidenceMissing = true;
            return draft;
        }

        draft.EvidencePartial = ctx.EvidenceTruncated;
        var total = Math.Max(ctx.TotalElementCount, ctx.Elements.Count);

        foreach (var element in ctx.Elements.Take(MaxElementExamples))
        {
            var html = ContentSafetyGuard.StripControl(element.Html).Trim();
            var tag = HtmlSnippetEditor.TagName(html);
            if (tag is null)
            {
                draft.EvidencePartial = true;
                continue;
            }

            if (ContentSafetyGuard.IsUnsafeHtml(html, allowRootTag?.Invoke(tag) == true ? tag : null))
            {
                draft.UnsafeEvidence = true;
                FixMetrics.RecordUnsafeEvidence(TemplateKey);
                continue;
            }

            var outcome = fix(element, html, tag);
            if (outcome is null)
            {
                draft.EvidencePartial = true;
                continue;
            }

            var number = draft.Examples.Count + 1;
            var selector = element.LastSelector is { } s && ContentSafetyGuard.IsSafeCssSelector(s) ? s : null;
            var before = ContentSafetyGuard.PrepareBefore(outcome.Before ?? html, out var truncated);

            draft.Examples.Add(new CodeExampleDto($"el-{number}", selector is null ? $"Element {number}" : $"Element {number} — {selector}",
                language, before, truncated, outcome.After, outcome.Notes, outcome.Placeholders, selector));

            draft.ValueDerived |= outcome.ValueDerived;
            draft.AssumedValue |= outcome.AssumedValue;
            if (outcome.Metadata is not null && draft.Metadata.Count == 0)
            {
                foreach (var (key, value) in outcome.Metadata) draft.Metadata[key] = value;
            }
        }

        if (draft.Examples.Count == 0)
        {
            draft.FixType = FixTypes.GuidanceOnly;
            draft.EvidenceMissing = !draft.UnsafeEvidence;
        }

        draft.Metadata["elementsAffected"] = total;
        draft.Metadata["elementsFixedByExamples"] = draft.Examples.Count;
        draft.OtherElementsCount = Math.Max(0, total - Math.Min(MaxElementExamples, ctx.Elements.Count));
        draft.OtherElementSelectors.AddRange(ctx.Elements.Skip(MaxElementExamples)
            .Select(e => e.LastSelector)
            .Where(s => s is not null && ContentSafetyGuard.IsSafeCssSelector(s))
            .Select(s => s!)
            .Take(MaxOtherSelectors));
        return draft;
    }
}

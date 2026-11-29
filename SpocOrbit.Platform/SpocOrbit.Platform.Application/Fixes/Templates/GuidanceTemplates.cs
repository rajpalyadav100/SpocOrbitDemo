namespace SpocOrbit.Platform.Application.Fixes.Templates;

/// <summary>Steps and references only (no code): used for structure rules, rules without a safe code change, and the
/// generic accessibility fallback. The affected selectors are listed in the metadata so people know where to look.</summary>
public sealed class GuidanceTemplate : FixTemplateBase
{
    public GuidanceTemplate(string templateKey, int baseConfidence, params string[] ruleCodes)
        : base(templateKey, 1, FixTypes.GuidanceOnly, baseConfidence, ruleCodes) { }

    public override FixDraft Generate(FixContext ctx)
    {
        var draft = new FixDraft(FixType);
        var total = Math.Max(ctx.TotalElementCount, ctx.Elements.Count);
        if (total > 0) draft.Metadata["elementsAffected"] = total;

        var selectors = ctx.Elements
            .Select(e => e.LastSelector)
            .Where(s => s is not null && ContentSafetyGuard.IsSafeCssSelector(s))
            .Select(s => s!)
            .Take(MaxOtherSelectors)
            .ToList();
        if (selectors.Count > 0) draft.Metadata["selectors"] = selectors;
        return draft;
    }
}

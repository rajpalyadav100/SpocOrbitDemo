export interface Fact { term: string; value: string; swatches?: string[] }

const humanize = (key: string): string => {
  const spaced = key.replace(/([a-z0-9])([A-Z])/g, '$1 $2').replace(/[_-]+/g, ' ').trim().toLowerCase();
  return spaced.charAt(0).toUpperCase() + spaced.slice(1);
};

const asText = (v: unknown): string => (typeof v === 'string' || typeof v === 'number' || typeof v === 'boolean' ? String(v) : JSON.stringify(v));

export function genericFacts(meta: Record<string, unknown>): Fact[] {
  return Object.entries(meta)
    .filter(([, v]) => v !== null && v !== undefined)
    .map(([k, v]) => ({ term: humanize(k), value: asText(v) }));
}

const num = (v: unknown): number | null => (typeof v === 'number' && Number.isFinite(v) ? v : null);
const str = (v: unknown): string | null => (typeof v === 'string' && v ? v : null);

function contrastFacts(m: Record<string, unknown>): Fact[] {
  const now = num(m.currentRatio ?? m.ratioBefore);
  const next = num(m.suggestedRatio ?? m.ratioAfter);
  const needs = num(m.requiredRatio ?? m.required);
  const fg = str(m.foreground ?? m.foregroundColor);
  const bg = str(m.background ?? m.backgroundColor);
  const sug = str(m.suggestedForeground ?? m.suggestedColor);
  if (now === null || next === null) return genericFacts(m);
  const facts: Fact[] = [{
    term: 'Contrast',
    value: `Contrast now ${now.toFixed(2)}:1 → suggested ${next.toFixed(2)}:1${needs !== null ? ` (needs ${needs}:1)` : ''}`,
  }];
  // Swatches always carry their hex text; colour is never the only signal.
  if (fg) facts.push({ term: 'Text colour now', value: fg, swatches: [fg] });
  if (sug) facts.push({ term: 'Suggested text colour', value: sug, swatches: [sug] });
  if (bg) facts.push({ term: 'Background', value: bg, swatches: [bg] });
  return facts;
}

function lengthFacts(m: Record<string, unknown>): Fact[] {
  const before = num(m.lengthBefore ?? m.currentLength);
  const rec = str(m.recommendedLength) ?? (num(m.recommendedLength) !== null ? String(m.recommendedLength) : null);
  if (before === null && rec === null) return genericFacts(m);
  return [
    ...(before !== null ? [{ term: 'Length now', value: `${before} characters` }] : []),
    ...(rec !== null ? [{ term: 'Recommended length', value: `${rec} characters` }] : []),
  ];
}

/** Per-template formatters (by `templateKey`); unknown templates and keys fall back to a humanized key/value list. */
export const metadataFormatters: Record<string, (meta: Record<string, unknown>) => Fact[]> = {
  'a11y.color-contrast': contrastFacts,
  'seo.title': lengthFacts,
  'seo.description': lengthFacts,
};

export function formatMetadata(templateKey: string | null | undefined, meta: Record<string, unknown> | null | undefined): Fact[] {
  if (!meta || Object.keys(meta).length === 0) return [];
  return (metadataFormatters[templateKey ?? ''] ?? genericFacts)(meta);
}

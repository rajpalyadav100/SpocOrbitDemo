import type { FixPlaceholder } from '../../../types/fixes';

// FE-FIX-001: helpers for showing code as text. Nothing here produces HTML strings; callers render the segments as
// React elements. Segments are for display only — `copyText` always receives the original string.

export interface CodeSegment { text: string; placeholder: boolean; changed: boolean }

export function splitPlaceholders(code: string, placeholders: FixPlaceholder[]): Array<{ text: string; placeholder: boolean }> {
  const tokens = placeholders.map((p) => p.token).filter(Boolean).sort((a, b) => b.length - a.length);
  const out: Array<{ text: string; placeholder: boolean }> = [];
  let i = 0;
  let plain = '';
  while (i < code.length) {
    const hit = tokens.find((t) => code.startsWith(t, i));
    if (hit) {
      if (plain) out.push({ text: plain, placeholder: false });
      plain = '';
      out.push({ text: hit, placeholder: true });
      i += hit.length;
    } else {
      plain += code[i++];
    }
  }
  if (plain) out.push({ text: plain, placeholder: false });
  return out;
}

const TOKEN = /\s+|[A-Za-z0-9_\-.]+|[^\sA-Za-z0-9_\-.]/g;

/** Highlight-only diff: a token of `after` is "changed" when `before` has no such token. Text is never altered. */
export function diffTokens(before: string | null, after: string): Array<{ text: string; changed: boolean }> {
  const known = new Set((before ?? '').match(TOKEN) ?? []);
  return (after.match(TOKEN) ?? []).map((text) => ({ text, changed: before !== null && !/^\s+$/.test(text) && !known.has(text) }));
}

/** Merges the placeholder and diff highlights into display segments (concatenated text === code). */
export function markCode(code: string, placeholders: FixPlaceholder[], diffAgainst?: string | null): CodeSegment[] {
  const marks: boolean[] = new Array(code.length).fill(false);
  const changed: boolean[] = new Array(code.length).fill(false);
  let at = 0;
  splitPlaceholders(code, placeholders).forEach((s) => {
    if (s.placeholder) marks.fill(true, at, at + s.text.length);
    at += s.text.length;
  });
  if (diffAgainst !== undefined) {
    at = 0;
    diffTokens(diffAgainst, code).forEach((t) => {
      if (t.changed) changed.fill(true, at, at + t.text.length);
      at += t.text.length;
    });
  }
  const out: CodeSegment[] = [];
  for (let i = 0; i < code.length; i++) {
    const last = out[out.length - 1];
    if (last && last.placeholder === marks[i] && last.changed === changed[i]) last.text += code[i];
    else out.push({ text: code[i], placeholder: marks[i], changed: changed[i] });
  }
  return out;
}

const BIDI = /[‎‏‪-‮⁦-⁩]/g;
/** Shows bidirectional control characters visibly so code cannot reorder itself on screen. Display only. */
export const showBidi = (text: string): string =>
  text.replace(BIDI, (c) => `‹U+${c.charCodeAt(0).toString(16).toUpperCase().padStart(4, '0')}›`);

/** Writes exactly `text` to the clipboard. 'fallback' means the caller should select the text for a manual copy. */
export async function copyText(text: string): Promise<'copied' | 'fallback'> {
  try {
    if (!navigator.clipboard?.writeText) return 'fallback';
    await navigator.clipboard.writeText(text);
    return 'copied';
  } catch {
    return 'fallback';
  }
}

/** Selects the contents of an element so the user can press Ctrl+C. */
export function selectContents(el: HTMLElement | null): void {
  if (!el) return;
  const range = document.createRange();
  range.selectNodeContents(el);
  const sel = window.getSelection();
  sel?.removeAllRanges();
  sel?.addRange(range);
}

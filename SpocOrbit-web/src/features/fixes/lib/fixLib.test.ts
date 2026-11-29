import { describe, it, expect } from 'vitest';
import { FIX_COPY, copiedWithPlaceholders, otherElements } from '../copy';
import { markCode } from './code';
import { isAllowedReferenceUrl } from './links';
import { formatMetadata } from './metadata';
import { presentationView } from './presentation';

describe('presentationView', () => {
  it('never makes a manual-review fix look ready: example label, collapsed, "Copy example"', () => {
    expect(presentationView('ManualReviewRequired')).toMatchObject({
      label: 'Example only · Manual review required', copyLabel: 'Copy example', collapseCode: true, tone: 'warning',
    });
    expect(presentationView('ReviewBeforeUse')).toMatchObject({ tone: 'caution', copyLabel: 'Copy code', collapseCode: false });
    expect(presentationView('ReadyToUse').label).toBe('Suggested fix · High confidence');
  });
});

describe('markCode', () => {
  it('keeps the code text intact while marking placeholders and changes', () => {
    const after = '<img alt="[Describe]" src="x">';
    const segments = markCode(after, [{ token: '[Describe]', hint: '' }], '<img src="x">');
    expect(segments.map((s) => s.text).join('')).toBe(after);
    expect(segments.some((s) => s.placeholder && s.text === '[Describe]')).toBe(true);
    expect(segments.some((s) => s.changed)).toBe(true);
  });
});

describe('links and metadata', () => {
  it('only allows https references on allowlisted hosts', () => {
    expect(isAllowedReferenceUrl('https://developer.mozilla.org/en-US/docs/Web')).toBe(true);
    expect(isAllowedReferenceUrl('https://evil.example.com/x')).toBe(false);
    expect(isAllowedReferenceUrl('http://www.w3.org/x')).toBe(false);
    expect(isAllowedReferenceUrl('javascript:alert(1)')).toBe(false);
  });

  it('shows hex text with colour swatches and humanizes unknown keys', () => {
    const facts = formatMetadata('a11y.color-contrast', { currentRatio: 2.85, suggestedRatio: 4.54, requiredRatio: 4.5, foreground: '#777777', suggestedForeground: '#595959' });
    expect(facts[0].value).toBe('Contrast now 2.85:1 → suggested 4.54:1 (needs 4.5:1)');
    expect(facts.filter((f) => f.swatches).map((f) => f.value)).toEqual(['#777777', '#595959']);
    expect(formatMetadata('unknown.template', { someOddKey: 3 })).toEqual([{ term: 'Some odd key', value: '3' }]);
  });
});

describe('fix wording', () => {
  it('uses none of the banned phrases', () => {
    const banned = /automatic|auto-fix|one-click|apply fix|guaranteed|will fix|fixed for you/i;
    const text = [JSON.stringify(FIX_COPY), copiedWithPlaceholders(2), otherElements(3)].join(' ');
    expect(text).not.toMatch(banned);
  });
});

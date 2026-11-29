import { describe, it, expect } from 'vitest';
import { isAllowedGuidanceUrl, isSafeExternalPageUrl, formatTarget, pageReasonText, durationText } from './format';
import { parseFiltersFromSearch, filtersToSearch } from './filters';

describe('accessibility lib', () => {
  it('allows only https dequeuniversity.com / www.w3.org guidance links', () => {
    expect(isAllowedGuidanceUrl('https://dequeuniversity.com/rules/axe/4.10/image-alt')).toBe(true);
    expect(isAllowedGuidanceUrl('https://www.w3.org/WAI/WCAG22/Understanding/non-text-content')).toBe(true);
    expect(isAllowedGuidanceUrl('http://dequeuniversity.com/x')).toBe(false);
    expect(isAllowedGuidanceUrl('https://dequeuniversity.com.evil.example/x')).toBe(false);
    expect(isAllowedGuidanceUrl('https://user:pw@www.w3.org/x')).toBe(false);
    expect(isAllowedGuidanceUrl('javascript:alert(1)')).toBe(false);
    expect(isAllowedGuidanceUrl(null)).toBe(false);
  });

  it('links page URLs only when http(s)', () => {
    expect(isSafeExternalPageUrl('https://example.com/a')).toBe(true);
    expect(isSafeExternalPageUrl('javascript:alert(1)')).toBe(false);
    expect(isSafeExternalPageUrl('data:text/html,x')).toBe(false);
  });

  it('formats targets, durations and reasons', () => {
    expect(formatTarget(['iframe#x', '.btn'])).toBe('iframe#x › .btn');
    expect(durationText(2210)).toBe('2.2 s');
    expect(pageReasonText('Failed', 'A11Y_TIMEOUT')).toMatch(/too long/);
    expect(pageReasonText('Failed', 'A11Y_UNEXPECTED')).toMatch(/retried on the next scan/);
    expect(pageReasonText('SkippedUnverified', null)).toMatch(/Verify ownership/);
    expect(pageReasonText('SkippedDisabled', null)).toMatch(/temporarily turned off/);
  });

  it('drops invalid filter params and round-trips valid ones', () => {
    const f = parseFiltersFromSearch(new URLSearchParams('severity=Bogus&reviewType=NeedsReview&page=0&url=a&sort=-detectedAt&ruleCode=A11Y_IMG_ALT'));
    expect(f).toEqual({ reviewType: 'NeedsReview', sort: '-detectedAt', ruleCode: 'A11Y_IMG_ALT' });
    expect(filtersToSearch({ ...f, page: 3 }).toString()).toContain('page=3');
  });
});

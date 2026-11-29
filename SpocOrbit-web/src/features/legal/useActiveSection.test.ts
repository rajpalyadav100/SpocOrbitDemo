import { describe, expect, it } from 'vitest';
import { renderHook } from '@testing-library/react';
import { useActiveSection } from './useActiveSection';

const IDS = ['overview', 'data-security', 'contact-us'] as const;

// FE-LEGAL-001 (jsdom has no IntersectionObserver: the fallback path)
describe('useActiveSection', () => {
  it('starts on the first section', () => {
    const { result } = renderHook(() => useActiveSection(IDS));
    expect(result.current[0]).toBe('overview');
  });

  it('starts on a deep-linked section and ignores unknown ids', () => {
    expect(renderHook(() => useActiveSection(IDS, 'data-security')).result.current[0]).toBe('data-security');
    expect(renderHook(() => useActiveSection(IDS, 'nope')).result.current[0]).toBe('overview');
  });
});

import { describe, expect, it } from 'vitest';
import { safeReturnPath } from './safeReturnPath';

describe('safeReturnPath (FE-LOGIN-001)', () => {
  it('keeps an in-app path with its query and hash', () => {
    expect(safeReturnPath({ pathname: '/websites', search: '?page=2', hash: '#list' })).toBe('/websites?page=2#list');
  });

  it('rejects paths that could leave the app or loop back to sign-in', () => {
    expect(safeReturnPath({ pathname: '//evil.example' })).toBeNull();
    expect(safeReturnPath({ pathname: '/\\evil.example' })).toBeNull();
    expect(safeReturnPath({ pathname: 'https://evil.example' })).toBeNull();
    expect(safeReturnPath({ pathname: '/login' })).toBeNull();
    expect(safeReturnPath(undefined)).toBeNull();
  });
});

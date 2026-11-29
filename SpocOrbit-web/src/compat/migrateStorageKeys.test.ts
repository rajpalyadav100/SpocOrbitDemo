import { describe, expect, it } from 'vitest';
import { migrateStorageKeys } from './migrateStorageKeys';

function fakeStorage(initial: Record<string, string> = {}): Storage {
  const data = new Map(Object.entries(initial));
  return {
    get length() { return data.size; },
    key: (i: number) => Array.from(data.keys())[i] ?? null,
    getItem: (k: string) => data.get(k) ?? null,
    setItem: (k: string, v: string) => { data.set(k, v); },
    removeItem: (k: string) => { data.delete(k); },
    clear: () => data.clear(),
  };
}

describe('migrateStorageKeys', () => {
  it('moves dg.* and devgrowth.* keys to spocorbit.* and removes the old ones', () => {
    const s = fakeStorage({ 'dg.problems.pageSize': '50', 'dg.fix.wrap': '1', 'devgrowth.pageSize': '25', 'devgrowth:organization': 'o1', other: 'x' });
    migrateStorageKeys(s);
    expect(s.getItem('spocorbit.problems.pageSize')).toBe('50');
    expect(s.getItem('spocorbit.fix.wrap')).toBe('1');
    expect(s.getItem('spocorbit.pageSize')).toBe('25');
    expect(s.getItem('spocorbit:organization')).toBe('o1');
    expect(s.getItem('dg.problems.pageSize')).toBeNull();
    expect(s.getItem('devgrowth.pageSize')).toBeNull();
    expect(s.getItem('other')).toBe('x');
  });

  it('does not overwrite an existing new key, but still removes the old one', () => {
    const s = fakeStorage({ 'dg.fix.wrap': '1', 'spocorbit.fix.wrap': '0' });
    migrateStorageKeys(s);
    expect(s.getItem('spocorbit.fix.wrap')).toBe('0');
    expect(s.getItem('dg.fix.wrap')).toBeNull();
  });

  it('is idempotent', () => {
    const s = fakeStorage({ 'dg.fix.wrap': '1' });
    migrateStorageKeys(s);
    migrateStorageKeys(s);
    expect(s.getItem('spocorbit.fix.wrap')).toBe('1');
    expect(s.length).toBe(1);
  });

  it('does not crash when storage throws', () => {
    const broken = { get length(): number { throw new Error('blocked'); } } as unknown as Storage;
    expect(() => migrateStorageKeys(broken)).not.toThrow();
  });
});

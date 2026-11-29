import { LEGACY_STORAGE_PREFIXES } from './legacyBrand';

/**
 * Copies pre-rename storage keys to their SpocOrbit names, then removes the old ones.
 * Runs once at app start, before the first preference read. An existing new key is never
 * overwritten. Storage that is unavailable or throws (private mode, blocked) is ignored,
 * so defaults simply apply.
 */
export function migrateStorageKeys(storage?: Storage): void {
  try {
    const target = storage ?? window.localStorage;
    const oldKeys: string[] = [];
    for (let i = 0; i < target.length; i++) {
      const key = target.key(i);
      if (key && LEGACY_STORAGE_PREFIXES.some(([oldPrefix]) => key.startsWith(oldPrefix))) oldKeys.push(key);
    }
    for (const oldKey of oldKeys) {
      const match = LEGACY_STORAGE_PREFIXES.find(([oldPrefix]) => oldKey.startsWith(oldPrefix))!;
      const newKey = match[1] + oldKey.slice(match[0].length);
      const value = target.getItem(oldKey);
      if (value !== null && target.getItem(newKey) === null) target.setItem(newKey, value);
      target.removeItem(oldKey);
    }
  } catch {
    /* storage unavailable: ignore */
  }
}

/** Migrates both web storage areas. */
export function migrateAllStorage(): void {
  try {
    migrateStorageKeys(window.localStorage);
  } catch { /* blocked */ }
  try {
    migrateStorageKeys(window.sessionStorage);
  } catch { /* blocked */ }
}

/**
 * FE-REN-001: the ONLY place the pre-rename (Dev Growth) identifiers may appear.
 * They exist so returning users' saved preferences can be carried over; nothing else
 * in the app should reference them. Remove once the migration window has passed.
 */

/** Old storage key prefix -> new prefix. Longest/most specific first. */
export const LEGACY_STORAGE_PREFIXES: ReadonlyArray<readonly [oldPrefix: string, newPrefix: string]> = [
  ['devgrowth.', 'spocorbit.'],
  ['devgrowth:', 'spocorbit:'],
  ['dg.', 'spocorbit.'],
];

/** Old build-time env var names, read only as a fallback by a future env helper. */
export const LEGACY_ENV_PREFIX = 'VITE_DEVGROWTH_';

/** Old display name, kept only for text-scan tests that must prove it is gone. */
export const LEGACY_DISPLAY_NAME_PATTERN = /dev[ _-]?growth/i;

/**
 * FE-HOME-001: "DevGrowth" is also an unrelated customer shown in the homepage "Trusted by" strip.
 * Its name and logo path live here so the no-legacy-brand scan stays strict everywhere else.
 * The logo is a raster file (the scan reads .svg files in public/).
 */
export const LEGACY_NAMED_PARTNER = { name: 'DevGrowth', logo: '/marketing/partners/devgrowth.png' } as const;

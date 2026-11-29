import { readdirSync, readFileSync, statSync } from 'node:fs';
import { join, relative, sep } from 'node:path';
import { describe, expect, it } from 'vitest';
import { LEGACY_DISPLAY_NAME_PATTERN } from './legacyBrand';

const ROOT = process.cwd();
const ALLOWED = new Set([join('src', 'compat', 'legacyBrand.ts'), join('src', 'compat', 'migrateStorageKeys.test.ts'), join('src', 'compat', 'noLegacyBrand.test.ts')]);

function walk(dir: string, out: string[] = []): string[] {
  for (const name of readdirSync(dir)) {
    const full = join(dir, name);
    if (statSync(full).isDirectory()) walk(full, out);
    else out.push(full);
  }
  return out;
}

describe('FE-REN-001 no legacy brand', () => {
  const files = [...walk(join(ROOT, 'src')), ...walk(join(ROOT, 'public')), join(ROOT, 'index.html'), join(ROOT, 'package.json'), join(ROOT, '.env.example')]
    .filter((f) => /\.(ts|tsx|scss|json|webmanifest|svg|html|example)$/.test(f))
    .filter((f) => !ALLOWED.has(relative(ROOT, f)));

  it('finds files to scan', () => {
    expect(files.length).toBeGreaterThan(50);
  });

  it('contains no "Dev Growth" variants outside src/compat', () => {
    const hits = files.filter((f) => LEGACY_DISPLAY_NAME_PATTERN.test(readFileSync(f, 'utf8'))).map((f) => relative(ROOT, f).split(sep).join('/'));
    expect(hits).toEqual([]);
  });

  it('contains no old dg- brand prefix', () => {
    const hits = files.filter((f) => /(^|[^A-Za-z0-9])dg-/.test(readFileSync(f, 'utf8'))).map((f) => relative(ROOT, f));
    expect(hits).toEqual([]);
  });

  it('has a valid manifest named SpocOrbit', () => {
    const m = JSON.parse(readFileSync(join(ROOT, 'public', 'manifest.webmanifest'), 'utf8'));
    expect(m.name).toBe('SpocOrbit');
    expect(m.short_name).toBe('SpocOrbit');
  });
});

/**
 * Derives the full working palette from a couple of brand seed colours, so a rename
 * or a per-tenant override is a small edit rather than a sweep across the app.
 */
export interface Palette {
  cyan: string;
  cyanDeep: string;
  navy: string;
  surface: string;
  shadowDark: string;
  shadowLight: string;
  danger: string;
  textMuted: string;
}

const DEFAULTS = {
  cyan: '#7410FB',
  navy: '#22094F',
};

export function derivePalette(primary?: string | null, accent?: string | null): Palette {
  const cyan = primary || DEFAULTS.cyan;
  const navy = accent || DEFAULTS.navy;
  return {
    cyan,
    cyanDeep: shade(cyan, -0.12),
    navy,
    surface: '#e0e5ec',
    shadowDark: '#a3b1c6',
    shadowLight: '#ffffff',
    danger: '#d0021b',
    textMuted: '#675f82',
  };
}

/** Lightens (positive) or darkens (negative) a hex colour by a ratio. */
function shade(hex: string, ratio: number): string {
  const n = parseInt(hex.replace('#', ''), 16);
  const clamp = (v: number) => Math.max(0, Math.min(255, Math.round(v)));
  const r = clamp(((n >> 16) & 0xff) * (1 + ratio));
  const g = clamp(((n >> 8) & 0xff) * (1 + ratio));
  const b = clamp((n & 0xff) * (1 + ratio));
  return `#${((r << 16) | (g << 8) | b).toString(16).padStart(6, '0')}`;
}

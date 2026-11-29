import { derivePalette, type Palette } from './palette';

/**
 * One place for anything that says SPOCDEV, so a rename or a per-tenant override is a
 * single edit rather than a search across the app. Colours are kept in sync with
 * styles/_tokens.scss.
 */
export const brand = {
  name: 'SpocDev',
  tagline: 'Build. Ship. Deliver.',
  /** Company that owns the product (unchanged by the rename). */
  companyName: 'SpocDev Technologies',
  /** The product's display name. */
  productName: 'SpocOrbit',
  appName: 'SpocOrbit Platform',

  /** Straight from the SPOCDEV mark. */
  colours: {
    cyan: '#7410FB',
    navy: '#22094F',
    grey: '#8D8F8F',
  },

  /** Storage keys, prefixed so an older build's keys are never half-read. */
  storage: {
    token: 'spocorbit:token',
    tokenExpiry: 'spocorbit:token-expiry',
    organization: 'spocorbit:organization',
  },

  events: {
    sessionExpired: 'spocorbit:session-expired',
    /** FE-MNT-001: the backend answered 503 SYSTEM.MAINTENANCE. */
    maintenance: 'spocorbit:maintenance',
  },
} as const;

/** The tenant appearance the app currently knows about (filled from sign-in later). */
export interface TenantAppearance {
  organizationName?: string;
  organizationPrimaryColor?: string | null;
  organizationAccentColor?: string | null;
}

/** Paints a tenant's colours onto the document root as CSS variables. */
export function applyTenantBranding(tenant: TenantAppearance | null): void {
  const palette: Palette = derivePalette(tenant?.organizationPrimaryColor, tenant?.organizationAccentColor);
  const root = document.documentElement;
  root.style.setProperty('--so-cyan', palette.cyan);
  root.style.setProperty('--so-cyan-deep', palette.cyanDeep);
  root.style.setProperty('--so-navy', palette.navy);
}

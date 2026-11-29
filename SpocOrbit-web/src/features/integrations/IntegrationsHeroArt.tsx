import type { CSSProperties } from 'react';
import { ART_LOGOS, type ArtLogo } from './integrationsContent';

/** White rounded tile holding one official integration logo (decorative; the figure carries the description). */
export function LogoTile({ logo, size = 44, className = '', style }: ArtLogo & { size?: number; className?: string; style?: CSSProperties }) {
  return (
    <span className={`so-int-tile ${className}`} style={style}>
      <img src={logo} alt="" width={size} height={size} loading="lazy" decoding="async" />
    </span>
  );
}

/** Centre SpocOrbit mark on a purple tile (white S from the official icon). */
export function HubTile({ className = '', style }: { className?: string; style?: CSSProperties }) {
  return (
    <span className={`so-int-hub ${className}`} style={style}>
      <img src="/brand/spocorbit-icon.png" alt="" width={72} height={72} decoding="async" />
    </span>
  );
}

/**
 * Stage geometry measured on the approved reference (stage = 505 × 262 units). Tiles sit on an arc around the
 * laptop: the middle tile of each side is further out than the top and bottom ones.
 */
const W = 505;
const H = 262;
const HUB = { x: 238, y: 128 };
const TILES: { key: keyof typeof ART_LOGOS; x: number; y: number }[] = [
  { key: 'google', x: 67, y: 32 },
  { key: 'analytics', x: 38, y: 110 },
  { key: 'wordpress', x: 67, y: 190 },
  { key: 'meta', x: 412, y: 32 },
  { key: 'ads', x: 442, y: 110 },
  { key: 'shopify', x: 412, y: 190 },
];
const at = (x: number, y: number): CSSProperties => ({ left: `${(x / W) * 100}%`, top: `${(y / H) * 100}%` });

/**
 * FE-INT-001 §2: hero illustration — laptop showing SpocOrbit with the integration hub, joined by dotted lines to
 * Google, Google Analytics and WordPress (left) and Meta, Google Ads and Shopify (right). Recreated from the
 * approved raster; scales as one unit so proportions and positions hold at every width.
 */
export function IntegrationsHeroArt() {
  return (
    <figure
      className="so-int-hero-art"
      aria-label="Illustration: SpocOrbit connected to Google, Google Analytics, WordPress, Meta, Google Ads and Shopify"
    >
      <div className="so-int-hero-art__stage" aria-hidden="true">
        <div className="so-pricing-laptop so-int-hero-art__laptop">
          <div className="so-pricing-laptop__screen">
            <div className="so-int-hero-art__screen">
              <img className="so-int-hero-art__brand" src="/brand/spocorbit-logo.png" alt="" width={96} height={21} decoding="async" />
            </div>
          </div>
          <div className="so-pricing-laptop__base" />
        </div>
        <svg className="so-int-hero-art__lines" viewBox={`0 0 ${W} ${H}`}>
          {TILES.map(({ key, x, y }) => (
            <g key={key}>
              <line x1={HUB.x} y1={HUB.y} x2={x} y2={y} />
              {[0.3, 0.55, 0.8].map((t) => (
                <circle key={t} cx={HUB.x + (x - HUB.x) * t} cy={HUB.y + (y - HUB.y) * t} r="3.2" />
              ))}
            </g>
          ))}
        </svg>
        <HubTile className="so-int-hero-art__hub" style={at(HUB.x, HUB.y)} />
        {TILES.map(({ key, x, y }) => (
          <LogoTile key={key} {...ART_LOGOS[key]} className="so-int-hero-art__tile" style={at(x, y)} />
        ))}
      </div>
    </figure>
  );
}

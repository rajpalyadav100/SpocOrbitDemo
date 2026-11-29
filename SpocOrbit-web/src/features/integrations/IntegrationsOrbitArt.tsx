import { ART_LOGOS } from './integrationsContent';
import { HubTile, LogoTile } from './IntegrationsHeroArt';

/** Tile positions on the orbit (percent of the panel), following the reference. */
const ORBIT: { key: keyof typeof ART_LOGOS; x: number; y: number }[] = [
  { key: 'google', x: 50, y: 15 },
  { key: 'ads', x: 24, y: 30 },
  { key: 'meta', x: 76, y: 33 },
  { key: 'wordpress', x: 17, y: 62 },
  { key: 'analytics', x: 82, y: 64 },
  { key: 'shopify', x: 31, y: 84 },
];

/**
 * FE-INT-001 §5: "How Integrations Work?" illustration — SpocOrbit hub on a podium inside a dotted orbit of
 * integration logos, on a lavender panel. Decorative recreation of the approved raster.
 */
export function IntegrationsOrbitArt() {
  return (
    <figure
      className="so-int-orbit"
      aria-label="Illustration: SpocOrbit at the centre of Google, Google Ads, Meta, WordPress, Google Analytics and Shopify"
    >
      <div className="so-int-orbit__stage" aria-hidden="true">
        <svg className="so-int-orbit__ring" viewBox="0 0 100 100" preserveAspectRatio="none">
          <ellipse cx="50" cy="55" rx="34" ry="38" />
        </svg>
        <span className="so-int-orbit__podium" />
        <HubTile className="so-int-orbit__hub" />
        {ORBIT.map(({ key, x, y }) => (
          <LogoTile
            key={key}
            {...ART_LOGOS[key]}
            size={40}
            className="so-int-orbit__tile"
            style={{ left: `${x}%`, top: `${y}%` }}
          />
        ))}
      </div>
    </figure>
  );
}

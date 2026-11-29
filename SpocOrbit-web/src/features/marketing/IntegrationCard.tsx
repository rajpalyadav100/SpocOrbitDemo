import { useState } from 'react';
import type { Integration } from './platformFeaturesContent';

/**
 * FE-MKT-004 §5: static integration card (approved logo in its original colours + name). Not a link and never
 * claims a live connection. A missing logo file hides the image and keeps the name (no broken-image icon).
 */
export function IntegrationCard({ name, logo, width, height }: Integration) {
  const [failed, setFailed] = useState(false);
  return (
    <div className="so-mkt-int-card">
      {!failed && (
        <img
          className="so-mkt-int-card__logo"
          src={logo}
          alt=""
          width={width}
          height={height}
          loading="lazy"
          decoding="async"
          onError={() => setFailed(true)}
        />
      )}
      <span className="so-mkt-int-card__name">{name}</span>
    </div>
  );
}

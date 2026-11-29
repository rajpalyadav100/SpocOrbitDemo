import { useState } from 'react';
import { ShieldCheck } from '../../components/icons';
import type { ComplianceEmblem, ComplianceItem } from './securityContent';

const STAR_ANGLES = Array.from({ length: 12 }, (_, i) => (i * Math.PI) / 6);

/**
 * Neutral emblem in the reference colours. Deliberately NOT the official ISO / AICPA / EU marks: those are shown only
 * when an approved file is configured in securityContent.ts (FE-SEC-001-NOTES.md).
 */
function Emblem({ kind }: { kind: ComplianceEmblem }) {
  switch (kind) {
    case 'iso':
      return (
        <svg viewBox="0 0 80 64" width="80" height="64" className="so-sec-compliance__emblem">
          <ellipse cx="40" cy="32" rx="30" ry="29" className="so-sec-compliance__globe" />
          <path d="M10 32h60M40 3v58M16 16c14 6 34 6 48 0M16 48c14-6 34-6 48 0" className="so-sec-compliance__globe" />
          <text x="40" y="43" textAnchor="middle" className="so-sec-compliance__iso">ISO</text>
        </svg>
      );
    case 'soc':
      return (
        <svg viewBox="0 0 64 64" width="64" height="64" className="so-sec-compliance__emblem">
          <circle cx="32" cy="32" r="30" className="so-sec-compliance__soc-ring" />
          <circle cx="32" cy="32" r="23" className="so-sec-compliance__soc-disc" />
          <text x="32" y="37" textAnchor="middle" className="so-sec-compliance__soc-text">SOC 2</text>
        </svg>
      );
    case 'gdpr':
      return (
        <svg viewBox="0 0 64 64" width="64" height="64" className="so-sec-compliance__emblem">
          <circle cx="32" cy="32" r="30" className="so-sec-compliance__gdpr-disc" />
          {STAR_ANGLES.map((a) => (
            <circle key={a} cx={32 + 21 * Math.sin(a)} cy={32 - 21 * Math.cos(a)} r="2" className="so-sec-compliance__gdpr-star" />
          ))}
          <path d="M27 31v-4a5 5 0 0 1 10 0v4" className="so-sec-compliance__gdpr-shackle" />
          <rect x="24.5" y="30" width="15" height="12" rx="2" className="so-sec-compliance__gdpr-lock" />
        </svg>
      );
    default:
      return <ShieldCheck size={58} strokeWidth={1.6} className="so-sec-compliance__emblem so-sec-compliance__emblem--shield" />;
  }
}

/** FE-SEC-001 §5: one standard (logo, name, caption). An approved logo that fails to load falls back to the emblem. */
export function ComplianceCard({ name, caption, emblem, logo }: ComplianceItem) {
  const [logoFailed, setLogoFailed] = useState(false);
  return (
    <div className="so-sec-compliance__item">
      <span className="so-sec-compliance__logo" aria-hidden="true">
        {logo && !logoFailed
          ? <img src={logo} alt="" height={64} loading="lazy" onError={() => setLogoFailed(true)} />
          : <Emblem kind={emblem} />}
      </span>
      <h3 className="so-sec-compliance__name">{name}</h3>
      <p className="so-sec-compliance__caption">{caption}</p>
    </div>
  );
}

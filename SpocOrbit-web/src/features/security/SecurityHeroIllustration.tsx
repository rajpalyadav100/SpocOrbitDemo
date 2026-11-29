import type { IconComponent } from '../../components/icons';
import { Cloud, Database, Fingerprint, ShieldCheck, UserShield } from '../../components/icons';
import { Plant } from '../marketing/PlatformDashboardPreview';

/** Large shield with padlock, overlapping the laptop's right side. */
function ShieldLock() {
  return (
    <svg className="so-sec-hero-art__shield" viewBox="0 0 120 140" width="120" height="140" aria-hidden="true">
      <defs>
        <linearGradient id="so-sec-shield" x1="0" y1="0" x2="1" y2="1">
          <stop offset="0" stopColor="#a66bff" />
          <stop offset="1" stopColor="#5b0fd6" />
        </linearGradient>
        <linearGradient id="so-sec-shield-rim" x1="0" y1="0" x2="1" y2="1">
          <stop offset="0" stopColor="#f3ecff" />
          <stop offset="1" stopColor="#c9b2fa" />
        </linearGradient>
      </defs>
      <path d="M60 4 112 22v40c0 36-22 62-52 74C30 124 8 98 8 62V22z" fill="url(#so-sec-shield-rim)" />
      <path d="M60 14 102 29v33c0 30-18 52-42 62-24-10-42-32-42-62V29z" fill="url(#so-sec-shield)" />
      <path d="M47 64V54a13 13 0 0 1 26 0v10" fill="none" stroke="#fff" strokeWidth="7" strokeLinecap="round" />
      <rect x="38" y="62" width="44" height="34" rx="6" fill="#fff" />
      <circle cx="60" cy="76" r="5" fill="#5b0fd6" />
      <rect x="57.5" y="78" width="5" height="9" rx="2" fill="#5b0fd6" />
    </svg>
  );
}

/** Orbit tiles around the laptop, clockwise from the left (reference positions). */
const ORBIT: { icon: IconComponent; pos: string; filled?: boolean }[] = [
  { icon: UserShield, pos: 'left' },
  { icon: Cloud, pos: 'top-left' },
  { icon: Database, pos: 'top-right', filled: true },
  { icon: Fingerprint, pos: 'right' },
  { icon: ShieldCheck, pos: 'bottom-right', filled: true },
];

/**
 * FE-SEC-001 §2: hero illustration — laptop showing the SpocOrbit mark, large shield and lock, plant, and five
 * security tiles (user, cloud, database, fingerprint, verified shield) on a dashed orbit over a lavender glow.
 * Inline recreation of the approved raster; purely decorative.
 */
export function SecurityHeroIllustration() {
  return (
    <div className="so-sec-hero-art" aria-hidden="true">
      <span className="so-sec-hero-art__glow" />
      <svg className="so-sec-hero-art__orbit" viewBox="0 0 400 300" preserveAspectRatio="none">
        <path d="M40 170C40 70 120 22 200 22s160 48 160 148" />
        <path d="M360 170c0 60-30 100-64 116" />
      </svg>
      {ORBIT.map(({ icon: Icon, pos, filled }) => (
        <span key={pos} className={`so-sec-hero-art__tile so-sec-hero-art__tile--${pos}${filled ? ' is-filled' : ''}`}>
          <Icon size={30} strokeWidth={1.7} />
        </span>
      ))}
      <div className="so-pricing-laptop so-sec-hero-art__laptop">
        <div className="so-pricing-laptop__screen">
          <div className="so-sec-hero-art__display">
            <img src="/brand/spocorbit-icon.png" alt="" width={96} height={96} />
          </div>
        </div>
        <div className="so-pricing-laptop__base" />
      </div>
      <Plant className="so-sec-hero-art__plant" />
      <ShieldLock />
    </div>
  );
}

import { Check } from '../../components/icons';
import { Plant } from './PlatformDashboardPreview';

/**
 * FE-MKT-005 §7: "Why Use SpocOrbit Reports?" illustration — plant, laptop showing the SpocOrbit logo, a report
 * envelope and a green success badge. Inline SVG/CSS recreation of the reference (no source asset supplied).
 */
export function ReportDeliveryIllustration() {
  return (
    <figure className="so-mkt-delivery" aria-label="Illustration: a SpocOrbit report delivered by email">
      <div className="so-mkt-delivery__scene" aria-hidden="true">
        <Plant className="so-mkt-delivery__plant" />
        <div className="so-pricing-laptop so-mkt-delivery__laptop">
          <div className="so-pricing-laptop__screen">
            <div className="so-mkt-delivery__screen">
              <img src="/brand/spocorbit-logo.png" alt="" width={150} height={33} loading="lazy" />
            </div>
          </div>
          <div className="so-pricing-laptop__base" />
        </div>
        <svg className="so-mkt-delivery__envelope" viewBox="0 0 96 72" width="96" height="72">
          <rect x="22" y="2" width="52" height="30" rx="3" className="so-mkt-delivery__env-paper" />
          <rect x="2" y="10" width="92" height="60" rx="8" className="so-mkt-delivery__env-body" />
          <path d="M4 16l44 30 44-30" className="so-mkt-delivery__env-flap" />
        </svg>
        <span className="so-mkt-delivery__badge"><Check size={20} strokeWidth={3} /></span>
      </div>
    </figure>
  );
}

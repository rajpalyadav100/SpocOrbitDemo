import { ShieldCheck } from '../../components/icons';
import { FeatureHero } from '../marketing/FeatureHero';
import { FeatureGrid } from '../marketing/FeatureGrid';
import { FeatureFinalCta } from '../marketing/FeatureFinalCta';
import { CtaGrowthArt } from '../marketing/CtaGrowthArt';
import { SecurityHeroIllustration } from './SecurityHeroIllustration';
import { ComplianceSection } from './ComplianceSection';
import { PrivacySection } from './PrivacySection';
import { ReliabilitySection } from './ReliabilitySection';
import { SECURITY_COMMITMENT, SECURITY_CTA, SECURITY_HERO } from './securityContent';

/**
 * FE-SEC-001: public Security & Trust page (/security), in the approved (revised) reference's section order:
 * hero, Our Security Commitment, Compliance & Standards, Data Privacy & Protection, Uptime & Reliability, final CTA.
 * Rendered inside PublicLayout (shared header and footer); static, no data fetching. Every claim lives in
 * securityContent.ts, gated by approval config (see FE-SEC-001-NOTES.md).
 */
export function SecurityTrustPage() {
  return (
    <div className="so-home so-mkt so-mkt--security">
      <FeatureHero content={SECURITY_HERO} preview={<SecurityHeroIllustration />} />
      <FeatureGrid content={SECURITY_COMMITMENT} />
      <ComplianceSection />
      <PrivacySection />
      <ReliabilitySection />
      <FeatureFinalCta content={SECURITY_CTA} icon={<ShieldCheck size={52} strokeWidth={1.6} />} art={<CtaGrowthArt />} />
    </div>
  );
}

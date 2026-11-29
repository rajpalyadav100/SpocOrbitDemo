import { Rocket } from '../../components/icons';
import { FeatureHero } from './FeatureHero';
import { FeatureGrid } from './FeatureGrid';
import { WhySection } from './WhySection';
import { IntegrationsSection } from './IntegrationsSection';
import { FeatureFinalCta } from './FeatureFinalCta';
import { CtaGrowthArt } from './CtaGrowthArt';
import { PlatformDashboardPreview } from './PlatformDashboardPreview';
import { WebsiteHealthIllustration } from './WebsiteHealthIllustration';
import { PLATFORM_CTA, PLATFORM_FEATURES, PLATFORM_HERO, PLATFORM_INTEGRATIONS, PLATFORM_WHY } from './platformFeaturesContent';

/**
 * FE-MKT-004: public Platform Features page (/features), in the approved reference's section order. Rendered inside
 * PublicLayout (shared header and footer); static, no data fetching.
 */
export function PlatformFeaturesPage() {
  return (
    <div className="so-home so-mkt so-mkt--platform">
      <FeatureHero content={PLATFORM_HERO} preview={<PlatformDashboardPreview />} />
      <FeatureGrid content={PLATFORM_FEATURES} plainIcons />
      <WhySection content={PLATFORM_WHY} illustration={<WebsiteHealthIllustration />} inlineAccent />
      <IntegrationsSection {...PLATFORM_INTEGRATIONS} />
      <FeatureFinalCta content={PLATFORM_CTA} icon={<Rocket size={52} strokeWidth={1.6} />} art={<CtaGrowthArt />} />
    </div>
  );
}

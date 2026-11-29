import { ChartColumn } from '../../components/icons';
import { FeatureHero } from './FeatureHero';
import { FeatureGrid } from './FeatureGrid';
import { WhySection } from './WhySection';
import { HowItWorks } from './HowItWorks';
import { AudienceGrid } from './AudienceGrid';
import { FeatureFinalCta } from './FeatureFinalCta';
import { OffPageOverviewPreview } from './OffPageOverviewPreview';
import { BacklinkNetworkIllustration } from './BacklinkNetworkIllustration';
import { CtaGrowthArt } from './CtaGrowthArt';
import {
  IDEAL_FOR, OFFPAGE_BREADCRUMB, OFFPAGE_CTA, OFFPAGE_HERO, OFFPAGE_HOW_IT_WORKS, OFFPAGE_WHY, TOOLKIT,
} from './offPageSeoContent';

/**
 * FE-MKT-002: public Off-Page SEO feature page (/features/off-page-seo), in the approved reference's section order.
 * Rendered inside PublicLayout (shared header and footer); static, no data fetching.
 */
export function OffPageSeoFeaturePage() {
  return (
    <div className="so-home so-mkt so-mkt--offpage">
      <FeatureHero breadcrumb={OFFPAGE_BREADCRUMB} content={OFFPAGE_HERO} preview={<OffPageOverviewPreview />} />
      <FeatureGrid content={TOOLKIT} plainIcons />
      <WhySection content={OFFPAGE_WHY} illustration={<BacklinkNetworkIllustration />} inlineAccent />
      <HowItWorks content={OFFPAGE_HOW_IT_WORKS} />
      <AudienceGrid title={IDEAL_FOR.title} audiences={IDEAL_FOR.audiences} />
      <FeatureFinalCta content={OFFPAGE_CTA} icon={<ChartColumn size={52} strokeWidth={1.6} />} art={<CtaGrowthArt />} />
    </div>
  );
}
